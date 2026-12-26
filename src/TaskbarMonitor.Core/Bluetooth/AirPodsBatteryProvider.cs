using System.Collections.Concurrent;
using System.Runtime.InteropServices.WindowsRuntime;
using TaskbarMonitor.Core.Battery;
using Windows.Devices.Bluetooth.Advertisement;

namespace TaskbarMonitor.Core.Bluetooth;

/// <summary>Nghe gói quảng bá BLE của AirPods trong vài giây. Chỉ nghe, không gửi gì tới tai nghe.</summary>
public sealed class AirPodsBatteryProvider : IBatteryProvider
{
    private static readonly TimeSpan ScanDuration = TimeSpan.FromSeconds(6);

    public string Name => "AirPods BLE";

    public async Task<IReadOnlyList<BatteryReading>> ReadAsync(CancellationToken cancellationToken)
    {
        var paired = PairedBluetoothDevices.GetAll()
            .Where(d => d.Name.Contains("AirPods", StringComparison.OrdinalIgnoreCase)).ToList();
        if (paired.Count == 0)
        {
            return [];
        }

        if (paired.Count > 1)
        {
            return paired.Select(d => Unavailable(d, "Đã ghép nhiều AirPods, không biết gói tin thuộc cái nào")).ToList();
        }

        var device = paired[0];
        var sightings = await ScanAsync(cancellationToken);
        var data = AirPodsSelector.Select(sightings, out var reason);
        if (data?.LowestEarbud is not { } percent)
        {
            return [Unavailable(device, reason ?? "Không có số liệu pin")];
        }

        var note = $"trái {Format(data.Left)}, phải {Format(data.Right)}, hộp {Format(data.Case)}; "
            + "sai số 10%, lấy từ AirPods duy nhất ở gần";
        return [BatteryReading.FromPercent(KeyOf(device), device.Name, Name, percent, isCurrent: true, device.IsConnected, note)];
    }

    private static async Task<IReadOnlyCollection<AirPodsSighting>> ScanAsync(CancellationToken cancellationToken)
    {
        // Sự kiện Received chạy trên luồng khác, nên cần collection an toàn đa luồng.
        var sightings = new ConcurrentQueue<AirPodsSighting>();
        var stopped = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Passive };

        watcher.Received += (_, args) =>
        {
            foreach (var section in args.Advertisement.ManufacturerData)
            {
                if (section.CompanyId == AirPodsAdvertisement.AppleCompanyId
                    && AirPodsAdvertisement.Parse(section.Data.ToArray()) is { } data)
                {
                    sightings.Enqueue(new AirPodsSighting(args.BluetoothAddress, args.RawSignalStrengthInDBm, data));
                }
            }
        };
        watcher.Stopped += (_, args) => stopped.TrySetResult(args.Error.ToString());

        watcher.Start();
        try
        {
            var finished = await Task.WhenAny(stopped.Task, Task.Delay(ScanDuration, cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
            if (finished == stopped.Task)
            {
                throw new InvalidOperationException($"Không quét được BLE: {await stopped.Task}");
            }
        }
        finally
        {
            watcher.Stop();
        }

        return sightings;
    }

    private BatteryReading Unavailable(PairedBluetoothDevice device, string reason) =>
        BatteryReading.Unavailable(KeyOf(device), device.Name, Name, device.IsConnected, reason);

    private static string KeyOf(PairedBluetoothDevice device) => BluetoothInstanceId.ToDeviceKey(device.Address);

    private static string Format(int? percent) => percent is { } value ? $"{value}%" : "?";
}
