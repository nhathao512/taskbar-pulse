using TaskbarMonitor.Core.Battery;

namespace TaskbarMonitor.Core.Bluetooth;

/// <summary>Đọc mức pin Windows lưu cho thiết bị Bluetooth đã ghép đôi (chủ yếu là Bluetooth Classic).</summary>
public sealed class WindowsStoredBatteryProvider : IBatteryProvider
{
    public string Name => "Windows";

    public Task<IReadOnlyList<BatteryReading>> ReadAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<BatteryReading>>(PairedBluetoothDevices.GetAll().Select(ToReading).ToList());

    private BatteryReading ToReading(PairedBluetoothDevice device)
    {
        var key = BluetoothInstanceId.ToDeviceKey(device.Address);
        return device.StoredBattery is { } percent
            ? BatteryReading.FromPercent(key, device.Name, Name, percent, device.IsConnected == true, device.IsConnected)
            : BatteryReading.Unavailable(key, device.Name, Name, device.IsConnected, "Windows không lưu mức pin");
    }
}
