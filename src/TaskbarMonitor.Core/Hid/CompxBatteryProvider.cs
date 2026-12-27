using TaskbarMonitor.Core.Battery;
using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Hid;

/// <summary>
/// Đọc pin chuột ATK, VXE, VGN, LAMZU qua dongle 2.4GHz. Các hãng này dùng chung chip CompX.
/// Có hai đời giao thức; kênh HID của dongle cho biết phải dùng đời nào.
/// </summary>
public sealed class CompxBatteryProvider : IBatteryProvider
{
    private const string Atk = "Chuột ATK / VXE";
    private const string Vxe = "Chuột VXE / VGN";
    private const string Lamzu = "Chuột LAMZU";

    // Chỉ gồm dongle có trong danh sách của atk-control, atkctl hoặc lamzu-battery.
    // Dongle không cho biết tên chuột, nên phần lớn chỉ hiện được tên hãng.
    private static readonly Dictionary<UsbId, string> Dongles = new[]
        {
            Ids(0x373B, Atk,
                0x101A, 0x101B, 0x1031, 0x1040, 0x104D, 0x1085, 0x10C9, 0x111A, 0x111B, 0x1159, 0x115E, 0x11A7,
                0x11A9, 0x11C8, 0x11CD, 0x11CE, 0x11D8, 0x11D9, 0x11DC, 0x11F4, 0x11FD, 0x11FE, 0x1216, 0x124F,
                0x1290, 0x1291, 0x12AF, 0x12CD, 0x12D1, 0x12EA, 0x12F5, 0x1302, 0x1315, 0x1332, 0x133E, 0x1346,
                0x1347, 0x1348, 0x134B),
            Ids(0x373B, "ATK VXE R1 SE+", 0x133F),
            Ids(0x3554, Vxe, 0xF505, 0xF58A, 0xF58D, 0xF58E),
            Ids(0x3554, Lamzu, 0xF50D, 0xF510),
        }
        .SelectMany(ids => ids).ToDictionary(d => d.Id, d => d.Name);

    private static readonly HidCapabilities NewChannel = new(
        AtkBatteryProtocol.UsagePage, AtkBatteryProtocol.Usage,
        AtkBatteryProtocol.ReportLength, AtkBatteryProtocol.ReportLength);
    private static readonly HidCapabilities OldChannel = new(
        CompxBatteryProtocol.UsagePage, CompxBatteryProtocol.Usage,
        CompxBatteryProtocol.ReportLength, CompxBatteryProtocol.ReportLength);

    public string Name => "CompX 2.4GHz";

    public async Task<IReadOnlyList<BatteryReading>> ReadAsync(CancellationToken cancellationToken)
    {
        var connected = HidDeviceEnumerator.GetInterfaces().Where(i => Dongles.ContainsKey(i.Id)).GroupBy(i => i.Id);
        return await Task.WhenAll(connected.Select(
            dongle => ReadDongleAsync(dongle.Key, dongle.Select(i => i.Path).ToList(), cancellationToken)));
    }

    private async Task<BatteryReading> ReadDongleAsync(
        UsbId id, IReadOnlyList<string> paths, CancellationToken cancellationToken)
    {
        var key = $"hid:{id}";
        var name = Dongles[id];
        try
        {
            int? percent;
            if (HidChannel.Find(paths, NewChannel) is { } newChannel)
            {
                percent = await HidChannel.QueryAsync(newChannel, AtkBatteryProtocol.CreateBatteryRequest(),
                    report => AtkBatteryProtocol.ParseBatteryReply(report), cancellationToken);
            }
            else if (HidChannel.Find(paths, OldChannel) is { } oldChannel)
            {
                percent = await HidChannel.QueryAsync(oldChannel, CompxBatteryProtocol.CreateBatteryRequest(),
                    report => CompxBatteryProtocol.ParseBatteryReply(report), cancellationToken);
            }
            else
            {
                return Unavailable("Dongle không có kênh đọc pin đã xác nhận, không gửi lệnh");
            }

            return percent is { } value
                ? BatteryReading.FromPercent(key, name, Name, value, isCurrent: true, isConnected: true)
                : Unavailable("Chuột không trả lời (có thể đang ngủ hoặc tắt)");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Unavailable($"Không mở được dongle: {ex.Message}");
        }

        BatteryReading Unavailable(string reason) =>
            BatteryReading.Unavailable(key, name, Name, isConnected: null, reason);
    }

    private static IEnumerable<(UsbId Id, string Name)> Ids(ushort vendor, string name, params ushort[] products) =>
        products.Select(product => (new UsbId(vendor, product), name));
}
