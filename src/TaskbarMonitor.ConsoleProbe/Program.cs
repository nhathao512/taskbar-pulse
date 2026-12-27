using System.Diagnostics;
using System.Text;
using TaskbarMonitor.Core.Battery;
using TaskbarMonitor.Core.Bluetooth;
using TaskbarMonitor.Core.Hid;
using TaskbarMonitor.Core.SystemStats;

// Chạy tới khi bấm Ctrl+C. Thêm "--seconds 20" để tự dừng.
Console.OutputEncoding = Encoding.UTF8;

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true; // Không tắt ngay, để còn in phần đo của chính app.
    stop.Cancel();
};

if (args is ["--seconds", var text] && int.TryParse(text, out var seconds) && seconds > 0)
{
    stop.CancelAfter(TimeSpan.FromSeconds(seconds));
}
else if (args.Length > 0)
{
    Console.Error.WriteLine("Cách dùng: TaskbarMonitor.ConsoleProbe [--seconds N]");
    return 1;
}

var batteryService = new BatteryService(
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

PrintHidDevices();
Console.WriteLine("\nĐang đọc pin (khoảng 6-8 giây)... CPU/RAM in mỗi giây, Ctrl+C để dừng.\n");

var clock = Stopwatch.StartNew();
try
{
    await Task.WhenAll(ShowBatteriesAsync(stop.Token), ShowSystemStatsAsync(stop.Token));
}
catch (OperationCanceledException)
{
    // Người dùng dừng app: bình thường.
}

PrintSelfUsage(clock.Elapsed);
return 0;

async Task ShowBatteriesAsync(CancellationToken token)
{
    // PeriodicTimer: bộ đếm giờ cho async, không chiếm luồng nào trong lúc chờ.
    using var timer = new PeriodicTimer(TimeSpan.FromSeconds(60));
    do
    {
        var snapshot = await batteryService.ReadAllAsync(token);
        var output = new StringBuilder($"\n=== PIN lúc {DateTime.Now:HH:mm:ss} ===\n");
        foreach (var reading in snapshot.Readings)
        {
            output.AppendLine(Describe(reading));
        }

        foreach (var error in snapshot.Errors)
        {
            output.AppendLine($"[LỖI] {error}");
        }

        Console.WriteLine(output);
    }
    while (await timer.WaitForNextTickAsync(token));
}

async Task ShowSystemStatsAsync(CancellationToken token)
{
    var reader = new SystemStatsReader();
    reader.Read();
    using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
    while (await timer.WaitForNextTickAsync(token))
    {
        var s = reader.Read();
        var cpu = s.CpuPercent is { } value ? $"{value,5:F1}%" : "không đọc được";
        Console.WriteLine($"CPU {cpu} | RAM {s.MemoryPercent,5:F1}% ({ToGb(s.UsedMemoryBytes):F1}/{ToGb(s.TotalMemoryBytes):F1} GB)");
    }
}

static string Describe(BatteryReading r)
{
    var battery = r.Status switch
    {
        BatteryStatus.Current => $"{r.Percent}%{(r.IsCharging ? " (đang sạc)" : "")}",
        BatteryStatus.LastKnown => $"{r.Percent}% (SỐ CŨ)",
        _ => "không đọc được pin",
    };
    var connection = r.IsConnected switch
    {
        true => "đang kết nối",
        false => "ngắt kết nối",
        null => "không rõ kết nối",
    };
    var note = r.Note is null ? "" : $" - {r.Note}";
    return $"- {r.Name}: {battery} | {connection} | nguồn: {r.Source}{note}";
}

static void PrintHidDevices()
{
    Console.WriteLine("=== THIẾT BỊ HID (VID:PID) ===");
    foreach (var device in HidDeviceEnumerator.GetPresentDevices())
    {
        Console.WriteLine($"- {device.Id}  {device.Name}  [{string.Join(", ", device.Kinds)}]");
    }
}

static void PrintSelfUsage(TimeSpan elapsed)
{
    using var self = Process.GetCurrentProcess();
    var cpu = 100.0 * self.TotalProcessorTime.TotalSeconds / elapsed.TotalSeconds / Environment.ProcessorCount;
    Console.WriteLine($"\n=== CHÍNH APP NÀY === chạy {elapsed.TotalSeconds:F0}s | CPU trung bình {cpu:F2}% toàn máy"
        + $" | RAM {self.WorkingSet64 / 1048576.0:F0} MB (riêng {self.PrivateMemorySize64 / 1048576.0:F0} MB)");
}

static double ToGb(ulong bytes) => bytes / 1073741824.0;
