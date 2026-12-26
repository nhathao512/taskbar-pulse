using TaskbarMonitor.Core.Battery;
using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Hid;

/// <summary>Đọc pin chuột ATK VXE R1 SE+ qua dongle 2.4GHz 373B:133F.</summary>
public sealed class AtkBatteryProvider : IBatteryProvider
{
    // Chỉ thêm mã khác khi có tài liệu xác nhận thiết bị đó dùng cùng giao thức.
    private static readonly UsbId Dongle = new(0x373B, 0x133F);
    private static readonly HidCapabilities BatteryChannel = new(
        AtkBatteryProtocol.UsagePage, AtkBatteryProtocol.Usage,
        AtkBatteryProtocol.ReportLength, AtkBatteryProtocol.ReportLength);
    private const string DeviceName = "ATK VXE R1 SE+";

    public string Name => "ATK 2.4GHz";

    public async Task<IReadOnlyList<BatteryReading>> ReadAsync(CancellationToken cancellationToken)
    {
        var paths = HidDeviceEnumerator.GetInterfacePaths(Dongle);
        if (paths.Count == 0)
        {
            return [];
        }

        var channel = HidChannel.Find(paths, BatteryChannel);
        if (channel is null)
        {
            return [Unavailable("Dongle không có kênh đọc pin đã xác nhận, không gửi lệnh")];
        }

        try
        {
            return [await HidChannel.QueryAsync(
                    channel, AtkBatteryProtocol.CreateBatteryRequest(),
                    report => AtkBatteryProtocol.ParseBatteryReply(report), cancellationToken) is { } percent
                ? BatteryReading.FromPercent($"hid:{Dongle}", DeviceName, Name, percent, isCurrent: true, isConnected: true)
                : Unavailable("Chuột không trả lời (có thể đang ngủ hoặc tắt)")];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [Unavailable($"Không mở được dongle: {ex.Message}")];
        }
    }

    private BatteryReading Unavailable(string reason) =>
        BatteryReading.Unavailable($"hid:{Dongle}", DeviceName, Name, isConnected: null, reason);
}
