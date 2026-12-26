using TaskbarMonitor.Core.Battery;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

namespace TaskbarMonitor.Core.Bluetooth;

/// <summary>
/// Đọc GATT Battery Service, chuẩn báo pin của Bluetooth Low Energy (BLE).
/// GATT tổ chức dữ liệu thiết bị thành service (nhóm) chứa characteristic (giá trị).
/// </summary>
public sealed class GattBatteryProvider : IBatteryProvider
{
    private static readonly TimeSpan DeviceTimeout = TimeSpan.FromSeconds(8);

    public string Name => "GATT";

    public async Task<IReadOnlyList<BatteryReading>> ReadAsync(CancellationToken cancellationToken)
    {
        var selector = BluetoothLEDevice.GetDeviceSelectorFromPairingState(true);
        var devices = await DeviceInformation.FindAllAsync(selector).AsTask(cancellationToken);
        return await Task.WhenAll(devices.Select(d => ReadDeviceAsync(d, cancellationToken)));
    }

    private async Task<BatteryReading> ReadDeviceAsync(DeviceInformation info, CancellationToken cancellationToken)
    {
        var key = $"ble:{info.Id}";
        var name = string.IsNullOrWhiteSpace(info.Name) ? "(không có tên)" : info.Name;
        bool? isConnected = null;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DeviceTimeout);
        var token = timeout.Token;

        try
        {
            using var device = await BluetoothLEDevice.FromIdAsync(info.Id).AsTask(token);
            if (device is null)
            {
                return Unavailable("Không mở được thiết bị BLE");
            }

            key = BluetoothInstanceId.ToDeviceKey(device.BluetoothAddress.ToString("X12"));
            isConnected = device.ConnectionStatus == BluetoothConnectionStatus.Connected;
            if (isConnected == false)
            {
                return Unavailable("BLE đang ngắt kết nối"); // Không tự kết nối lại để khỏi đánh thức thiết bị.
            }

            var services = await device.GetGattServicesForUuidAsync(GattServiceUuids.Battery).AsTask(token);
            try
            {
                if (services.Status != GattCommunicationStatus.Success)
                {
                    return Unavailable($"Không đọc được service GATT: {services.Status}");
                }

                if (services.Services.Count == 0)
                {
                    return Unavailable("Không có GATT Battery Service");
                }

                var characteristics = await services.Services[0]
                    .GetCharacteristicsForUuidAsync(GattCharacteristicUuids.BatteryLevel).AsTask(token);
                if (characteristics.Status != GattCommunicationStatus.Success || characteristics.Characteristics.Count == 0)
                {
                    return Unavailable($"Không đọc được Battery Level: {characteristics.Status}");
                }

                // Uncached: hỏi thẳng thiết bị, không lấy giá trị Windows nhớ từ trước.
                var result = await characteristics.Characteristics[0]
                    .ReadValueAsync(BluetoothCacheMode.Uncached).AsTask(token);
                if (result.Status != GattCommunicationStatus.Success || result.Value.Length < 1)
                {
                    return Unavailable($"Không đọc được giá trị pin: {result.Status}");
                }

                var percent = DataReader.FromBuffer(result.Value).ReadByte();
                return BatteryReading.FromPercent(key, name, Name, percent, isCurrent: true, isConnected);
            }
            finally
            {
                foreach (var service in services.Services)
                {
                    service.Dispose();
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Unavailable("Thiết bị không trả lời kịp");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Unavailable($"Lỗi đọc BLE: {ex.Message}");
        }

        BatteryReading Unavailable(string reason) => BatteryReading.Unavailable(key, name, Name, isConnected, reason);
    }
}
