using TaskbarMonitor.Core.Battery;
using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Hid;

/// <summary>
/// Đọc pin chuột ATK, VXE, VGN, LAMZU, Pulsar và vài hãng khác qua dongle 2.4GHz. Các hãng này dùng chung chip CompX.
/// Có hai đời giao thức; kênh HID của dongle cho biết phải dùng đời nào.
/// </summary>
public sealed class CompxBatteryProvider : IBatteryProvider
{
    private const string Atk = "Chuột ATK / VXE";
    private const string Vxe = "Chuột VXE / VGN";
    private const string Lamzu = "Chuột LAMZU";

    // Chỉ gồm dongle có trong danh sách của atk-control, atkctl, lamzu-battery hoặc battery-hub.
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
            Ids(0x391D, "Chuột VGN", 0x1A05, 0x1A1A, 0x1A2F, 0x1A30, 0x1A31, 0x1A32, 0x1A33),
            Ids(0x3710, "Chuột Pulsar", 0x5406),
            Ids(0x33E4, "Chuột G-Wolves", 0x3854),
            Ids(0x046A, "Chuột CHERRY XTRFY", 0x0330),
            Ids(0x35BB, "Edifier HECATE G3M Pro", 0xD3FB),
            Ids(0x379A, "HATOR Quasar 3 Pro", 0x3328),
        }
        .SelectMany(ids => ids).ToDictionary(d => d.Id, d => d.Name);

    // Khi cắm dây vào máy tính, chuột tách khỏi dongle và hiện thành một thiết bị khác.
    private static readonly Dictionary<UsbId, UsbId> DongleOfCable = new()
    {
        [new UsbId(0x373B, 0x12DC)] = new UsbId(0x373B, 0x133F), // ATK VXE R1 SE+
    };

    private static readonly HidCapabilities NewChannel = new(
        AtkBatteryProtocol.UsagePage, AtkBatteryProtocol.Usage,
        AtkBatteryProtocol.ReportLength, AtkBatteryProtocol.ReportLength);
    private static readonly HidCapabilities OldChannel = new(
        CompxBatteryProtocol.UsagePage, CompxBatteryProtocol.Usage,
        CompxBatteryProtocol.ReportLength, CompxBatteryProtocol.ReportLength);

    public string Name => "CompX 2.4GHz";

    public async Task<IReadOnlyList<BatteryReading>> ReadAsync(CancellationToken cancellationToken)
    {
        var interfaces = HidDeviceEnumerator.GetInterfaces();
        var cables = interfaces.Where(i => DongleOfCable.ContainsKey(i.Id)).ToLookup(i => DongleOfCable[i.Id], i => i.Path);
        var dongles = interfaces.Where(i => Dongles.ContainsKey(i.Id)).ToLookup(i => i.Id, i => i.Path);

        // Cắm dây thì dongle không còn liên lạc được với chuột, nên ưu tiên hỏi qua dây.
        return await Task.WhenAll(cables.Select(c => c.Key).Union(dongles.Select(d => d.Key)).Select(id =>
            cables.Contains(id)
                ? ReadAsync(id, cables[id].ToList(), isOnCable: true, cancellationToken)
                : ReadAsync(id, dongles[id].ToList(), isOnCable: false, cancellationToken)));
    }

    private async Task<BatteryReading> ReadAsync(
        UsbId id, IReadOnlyList<string> paths, bool isOnCable, CancellationToken cancellationToken)
    {
        var key = $"hid:{id}";
        var name = Dongles[id];
        try
        {
            (int Percent, bool IsCharging)? battery;
            if (HidChannel.Find(paths, NewChannel) is { } newChannel)
            {
                battery = await ReadNewAsync(newChannel, isOnCable, cancellationToken);
            }
            else if (!isOnCable && HidChannel.Find(paths, OldChannel) is { } oldChannel)
            {
                battery = await HidChannel.QueryAsync(oldChannel, CompxBatteryProtocol.CreateBatteryRequest(),
                    report => CompxBatteryProtocol.ParseBatteryReply(report), cancellationToken);
            }
            else
            {
                return Unavailable("Thiết bị không có kênh đọc pin đã xác nhận, không gửi lệnh");
            }

            return battery is { } b
                ? BatteryReading.FromPercent(key, name, Name, b.Percent, isCurrent: true, isConnected: true,
                    isOnCable ? "cắm dây vào máy tính" : null) with { IsCharging = b.IsCharging }
                : Unavailable("Chuột không trả lời (có thể đang ngủ hoặc tắt)");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Unavailable($"Không mở được thiết bị: {ex.Message}");
        }

        BatteryReading Unavailable(string reason) =>
            BatteryReading.Unavailable(key, name, Name, isConnected: null, reason);
    }

    private static async Task<(int, bool)?> ReadNewAsync(string path, bool isOnCable, CancellationToken cancellationToken)
    {
        var percent = await HidChannel.QueryAsync(path, AtkBatteryProtocol.CreateBatteryRequest(isOnCable),
            report => AtkBatteryProtocol.ParseBatteryReply(report), cancellationToken);
        if (percent is not { } value)
        {
            return null;
        }

        var isCharging = await HidChannel.QueryAsync(path, AtkBatteryProtocol.CreateChargingRequest(isOnCable),
            report => AtkBatteryProtocol.ParseChargingReply(report), cancellationToken);
        return (value, isCharging == true);
    }

    private static IEnumerable<(UsbId Id, string Name)> Ids(ushort vendor, string name, params ushort[] products) =>
        products.Select(product => (new UsbId(vendor, product), name));
}
