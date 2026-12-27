using TaskbarMonitor.Core.Battery;
using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Hid;

/// <summary>Đọc pin chuột và bàn phím Logitech qua đầu thu Lightspeed, Unifying và Bolt.</summary>
public sealed class LogitechBatteryProvider : IBatteryProvider
{
    private const ushort Logitech = 0x046D;
    private const string LightspeedName = "Thiết bị Logitech Lightspeed";
    private const byte SlotsOnSharedReceiver = 6;

    // Đầu thu Lightspeed đi kèm đúng một thiết bị; Unifying và Bolt ghép được tới sáu.
    private static readonly HashSet<ushort> LightspeedReceivers =
        [0xC539, 0xC53A, 0xC53D, 0xC53F, 0xC541, 0xC545, 0xC547, 0xC54D];
    private static readonly HashSet<ushort> SharedReceivers = [0xC52B, 0xC532, 0xC548];

    private static readonly HidCapabilities Channel = new(
        LogitechBatteryReader.UsagePage, LogitechBatteryReader.Usage,
        LogitechBatteryReader.ReportLength, LogitechBatteryReader.ReportLength);

    public string Name => "Logitech HID++";

    public async Task<IReadOnlyList<BatteryReading>> ReadAsync(CancellationToken cancellationToken)
    {
        var receivers = HidDeviceEnumerator.GetInterfaces()
            .Where(i => i.Id.VendorId == Logitech
                && (LightspeedReceivers.Contains(i.Id.ProductId) || SharedReceivers.Contains(i.Id.ProductId)))
            .GroupBy(i => i.Id);

        var results = await Task.WhenAll(receivers.Select(
            r => ReadReceiverAsync(r.Key, r.Select(i => i.Path).ToList(), cancellationToken)));
        return results.SelectMany(r => r).ToList();
    }

    private async Task<IReadOnlyList<BatteryReading>> ReadReceiverAsync(
        UsbId id, IReadOnlyList<string> paths, CancellationToken cancellationToken)
    {
        var isLightspeed = LightspeedReceivers.Contains(id.ProductId);
        if (HidChannel.Find(paths, Channel) is not { } path)
        {
            return [Unavailable(1, "Đầu thu không có kênh đọc pin đã xác nhận, không gửi lệnh")];
        }

        try
        {
            // Chờ ngắn vì phải hỏi lần lượt nhiều vị trí, trong đó thường có chỗ trống.
            await using var exchange = new HidExchange(path, TimeSpan.FromMilliseconds(500), maxAttempts: 1);
            var reader = new LogitechBatteryReader(exchange);

            var readings = new List<BatteryReading>();
            for (byte slot = 1; slot <= (isLightspeed ? 1 : SlotsOnSharedReceiver); slot++)
            {
                if (await reader.ReadAsync(slot, cancellationToken) is { } device)
                {
                    readings.Add(ToReading(slot, device));
                }
                else if (isLightspeed)
                {
                    readings.Add(Unavailable(slot, "Thiết bị không trả lời (có thể đang ngủ hoặc tắt)"));
                }
            }

            return readings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [Unavailable(1, $"Không mở được đầu thu: {ex.Message}")];
        }

        BatteryReading ToReading(byte slot, LogitechDevice device)
        {
            var name = device.Name is null ? DefaultName(slot) : $"Logitech {device.Name}";
            if (device.Percent is not { } percent)
            {
                return BatteryReading.Unavailable(KeyOf(slot), name, Name, isConnected: true, "Thiết bị không báo % pin");
            }

            var notes = new[]
            {
                device.IsEstimated ? "ước tính từ điện áp pin" : null,
                device.IsCharging ? "đang sạc" : null,
            }.Where(n => n is not null).ToList();
            return BatteryReading.FromPercent(
                KeyOf(slot), name, Name, percent, isCurrent: true, isConnected: true,
                notes.Count > 0 ? string.Join(", ", notes) : null);
        }

        BatteryReading Unavailable(byte slot, string reason) =>
            BatteryReading.Unavailable(KeyOf(slot), DefaultName(slot), Name, isConnected: null, reason);

        string KeyOf(byte slot) => $"hid:{id}:{slot}";
        string DefaultName(byte slot) => isLightspeed ? LightspeedName : $"Thiết bị Logitech số {slot}";
    }
}
