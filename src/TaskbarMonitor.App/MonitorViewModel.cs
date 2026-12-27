using System.IO;
using System.Windows.Threading;
using TaskbarMonitor.Core.Battery;
using TaskbarMonitor.Core.Bluetooth;
using TaskbarMonitor.Core.Hid;
using TaskbarMonitor.Core.Settings;
using TaskbarMonitor.Core.SystemStats;

namespace TaskbarMonitor.App;

/// <summary>Đọc số liệu định kỳ và giữ trạng thái cho mọi cửa sổ.</summary>
public sealed class MonitorViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan BatteryInterval = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan StaleAge = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan DeviceSettleTime = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan StatsInterval = TimeSpan.FromSeconds(2);

    private readonly BatteryService _batteryService = new(
    [
        new GattBatteryProvider(),
        new AirPodsBatteryProvider(),
        new WindowsStoredBatteryProvider(),
        new CompxBatteryProvider(),
        new LogitechBatteryProvider(),
        new RazerBatteryProvider(),
        new MouseBatteryProvider(),
        new AulaBatteryProvider(),
    ]);
    private readonly SystemStatsReader _statsReader = new();
    private readonly LowBatteryDetector _lowBatteryDetector = new();
    private readonly DispatcherTimer _alertTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private readonly JsonFileStore<AppSettings> _settingsStore;
    private readonly JsonFileStore<KnownDevice[]> _historyStore;
    private readonly DeviceHistory _history;
    private readonly CancellationTokenSource _stop = new();

    private readonly SemaphoreSlim _batteryLock = new(1, 1);
    private IReadOnlySet<UsbId> _hidIds = new HashSet<UsbId>();
    private bool _isCheckingDevices;
    private DateTime _batteriesReadAt;

    private IReadOnlyList<BatteryReading> _readings = [];
    private IReadOnlyList<DeviceRow> _devices = [];
    private IReadOnlyList<DeviceRow> _taskbarDevices = [];
    private AppSettings _settings;
    private double _cpuPercent;
    private double _memoryPercent;
    private string _cpuText = "…";
    private string _memoryText = "…";
    private string _statusText = "Đang đọc pin…";

    public MonitorViewModel(string dataFolder)
    {
        _alertTimer.Tick += (_, _) => RaiseLowBatteryAlerts();
        _settingsStore = new JsonFileStore<AppSettings>(Path.Combine(dataFolder, "settings.json"));
        _historyStore = new JsonFileStore<KnownDevice[]>(Path.Combine(dataFolder, "devices.json"));
        _settings = _settingsStore.Load() ?? new AppSettings();
        _history = new DeviceHistory(_historyStore.Load() ?? []);
    }

    /// <summary>Phát khi có thiết bị vừa tụt dưới ngưỡng.</summary>
    public event Action<BatteryReading>? LowBattery;

    /// <summary>Phát sau mỗi lần số liệu thay đổi, cho phần không dùng binding như icon khay.</summary>
    public event Action? Updated;

    public IReadOnlyList<DeviceRow> Devices { get => _devices; private set => Set(ref _devices, value); }
    /// <summary>Taskbar chật nên chỉ hiện thiết bị đã biết mức pin; bảng nhỏ vẫn liệt kê đủ.</summary>
    public IReadOnlyList<DeviceRow> TaskbarDevices { get => _taskbarDevices; private set => Set(ref _taskbarDevices, value); }

    public double CpuPercent { get => _cpuPercent; private set => Set(ref _cpuPercent, value); }
    public double MemoryPercent { get => _memoryPercent; private set => Set(ref _memoryPercent, value); }
    public string CpuText { get => _cpuText; private set => Set(ref _cpuText, value); }
    public string MemoryText { get => _memoryText; private set => Set(ref _memoryText, value); }
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }

    public IReadOnlyList<KnownDevice> KnownDevices => _history.Devices;

    public AppSettings Settings
    {
        get => _settings;
        set
        {
            _settings = value;
            _settingsStore.Save(value);
            ShowReadings();

            // Đang kéo thanh ngưỡng thì chờ người dùng dừng tay rồi mới xét, để không báo giữa chừng.
            _alertTimer.Stop();
            _alertTimer.Start();
        }
    }

    public string CreateDiagnostics() => HidDiagnostics.Create(
        typeof(MonitorViewModel).Assembly.GetName().Version?.ToString(3) ?? "?", _readings);

    public void Start()
    {
        _ = RunPeriodicallyAsync(BatteryInterval, ReadBatteriesAsync);
        _ = RunPeriodicallyAsync(StatsInterval, () =>
        {
            ReadStats();
            return Task.CompletedTask;
        });
    }

    /// <summary>Đọc pin ngay nếu số đang hiện đã cũ, dùng khi người dùng mở bảng.</summary>
    public async void RefreshIfStale()
    {
        if (DateTime.UtcNow - _batteriesReadAt > StaleAge && _batteryLock.CurrentCount > 0)
        {
            await RunSafelyAsync(ReadBatteriesAsync);
        }
    }

    /// <summary>
    /// Gọi khi Windows báo danh sách thiết bị thay đổi. Chỉ đọc pin nếu có thiết bị HID vừa cắm hoặc rút,
    /// vì Windows phát tin này rất nhiều lần và cho mọi loại thiết bị.
    /// </summary>
    public async void OnDevicesChanged()
    {
        if (_isCheckingDevices)
        {
            return;
        }

        _isCheckingDevices = true;
        await RunSafelyAsync(async () =>
        {
            await Task.Delay(DeviceSettleTime, _stop.Token); // Thiết bị vừa cắm cần chút thời gian mới sẵn sàng.
            _isCheckingDevices = false; // Tin đến từ lúc này trở đi phải được kiểm tra lại.
            if (!_hidIds.SetEquals(await Task.Run(HidDeviceEnumerator.GetPresentIds)))
            {
                await ReadBatteriesAsync();
            }
        });
    }

    public void Dispose()
    {
        _alertTimer.Stop();
        _stop.Cancel();
        _stop.Dispose();
    }

    private async Task RunPeriodicallyAsync(TimeSpan interval, Func<Task> action)
    {
        var token = _stop.Token;
        using var timer = new PeriodicTimer(interval);
        try
        {
            do
            {
                await RunSafelyAsync(action);
            }
            while (await timer.WaitForNextTickAsync(token));
        }
        catch (OperationCanceledException)
        {
            // App đang thoát.
        }
    }

    private async Task RunSafelyAsync(Func<Task> action)
    {
        try
        {
            // Sau mỗi await, WPF tự quay lại luồng giao diện, nên cập nhật thuộc tính ở đây là an toàn.
            await action();
        }
        catch (Exception) when (_stop.IsCancellationRequested)
        {
            // App đang thoát.
        }
        catch (Exception ex)
        {
            StatusText = $"Lỗi: {ex.Message}"; // Một lần lỗi không làm dừng các lần đọc sau.
        }
    }

    private async Task ReadBatteriesAsync()
    {
        // Hai lần đọc cùng lúc sẽ tranh nhau gói trả lời của dongle, nên phải xếp hàng.
        await _batteryLock.WaitAsync(_stop.Token);
        try
        {
            await ReadBatteriesCoreAsync();
        }
        finally
        {
            _batteryLock.Release();
        }
    }

    private async Task ReadBatteriesCoreAsync()
    {
        _hidIds = await Task.Run(HidDeviceEnumerator.GetPresentIds);
        var snapshot = await _batteryService.ReadAllAsync(_stop.Token);
        _readings = _history.Apply(snapshot.Readings, isComplete: snapshot.Errors.Count == 0, DateTimeOffset.Now);
        _batteriesReadAt = DateTime.UtcNow;
        ShowReadings();

        StatusText = snapshot.Errors.Count == 0
            ? $"Cập nhật lúc {DateTime.Now:HH:mm:ss}" : $"Lỗi: {string.Join("; ", snapshot.Errors)}";

        RaiseLowBatteryAlerts();
        _historyStore.Save([.. _history.Devices]);
    }

    private void RaiseLowBatteryAlerts()
    {
        _alertTimer.Stop();
        foreach (var reading in _lowBatteryDetector.Check(VisibleReadings(), Settings.LowBatteryThreshold))
        {
            LowBattery?.Invoke(reading);
        }
    }

    private void ReadStats()
    {
        var sample = _statsReader.Read();
        if (sample.CpuPercent is { } cpu)
        {
            CpuPercent = cpu;
            CpuText = $"{cpu:F0}%";
        }

        MemoryPercent = sample.MemoryPercent;
        MemoryText = $"{sample.MemoryPercent:F0}% · {ToGb(sample.UsedMemoryBytes):F1}/{ToGb(sample.TotalMemoryBytes):F1} GB";
        Updated?.Invoke();
    }

    private void ShowReadings()
    {
        Devices = VisibleReadings().Select(r => DeviceRow.From(r, Settings.LowBatteryThreshold)).ToList();
        TaskbarDevices = Devices.Where(d => d.HasPercent).ToList();
        Updated?.Invoke();
    }

    private IEnumerable<BatteryReading> VisibleReadings() =>
        _readings.Where(r => !Settings.HiddenDeviceKeys.Contains(r.DeviceKey));

    private static double ToGb(ulong bytes) => bytes / 1073741824.0;
}
