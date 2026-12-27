using TaskbarMonitor.Core.Battery;
using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Hid;

/// <summary>AULA F75: đọc pin qua dongle 2.4GHz 3554:FA09. Cổng có dây 258A:010C chỉ được nhận diện, không gửi lệnh.</summary>
public sealed class AulaBatteryProvider : IBatteryProvider
{
    private static readonly UsbId Dongle = new(0x3554, 0xFA09);
    private static readonly UsbId Wired = new(0x258A, 0x010C);
    private static readonly HidCapabilities BatteryChannel = new(
        AulaBatteryProtocol.UsagePage, AulaBatteryProtocol.Usage,
        AulaBatteryProtocol.ReportLength, AulaBatteryProtocol.ReportLength);

    // Cùng một khóa cho cả hai chế độ, để bàn phím không thành hai thiết bị khi gạt công tắc.
    private const string DeviceKey = "hid:aula-f75";
    private const string DeviceName = "AULA F75";

    public string Name => "AULA";

    public async Task<IReadOnlyList<BatteryReading>> ReadAsync(CancellationToken cancellationToken)
    {
        if (HidDeviceEnumerator.GetInterfacePaths(Wired).Count > 0)
        {
            return [Unavailable(true, "Đang cắm dây; chưa có cách đọc % pin qua cổng này, hãy gạt sang 2.4G")];
        }

        var paths = HidDeviceEnumerator.GetInterfacePaths(Dongle);
        if (paths.Count == 0)
        {
            return [];
        }

        if (HidChannel.Find(paths, BatteryChannel) is not { } channel)
        {
            return [Unavailable(null, "Dongle không có kênh đọc pin đã xác nhận, không gửi lệnh")];
        }

        try
        {
            var battery = await HidChannel.QueryAsync(
                channel, AulaBatteryProtocol.CreateBatteryRequest(),
                report => AulaBatteryProtocol.ParseBatteryReply(report), cancellationToken);

            return [battery is { } b
                ? BatteryReading.FromPercent(DeviceKey, DeviceName, Name, b.Percent, isCurrent: true, isConnected: true,
                    b.IsPowered ? "số có thể cao hơn thực tế" : null) with { IsCharging = b.IsPowered }
                : Unavailable(null, "Bàn phím không trả lời (có thể đang ngủ hoặc tắt), gõ một phím rồi thử lại")];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [Unavailable(null, $"Không mở được dongle: {ex.Message}")];
        }
    }

    private BatteryReading Unavailable(bool? isConnected, string reason) =>
        BatteryReading.Unavailable(DeviceKey, DeviceName, Name, isConnected, reason);
}
