using TaskbarMonitor.Core.Hid;
using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Tests;

public class MouseCatalogTests
{
    // Các mẫu "đã ghi lại" lấy từ gói tin thật trong tài liệu của các dự án tham khảo.
    public static TheoryData<string, string, int?, bool> Replies => new()
    {
        { "Page", "00 A1 00 02 02 00 83 01 60", 96, true },   // Đã ghi lại từ WLmouse Beast X Max.
        { "Page", "00 A1 00 02 02 00 83 00 64", 100, false }, // Đã ghi lại từ Glorious Model O 2 PRO.
        { "Page", "00 A4 00 02 02 00 83 00 00", null, false },
        { "Asus", "00 12 07 00 00 35 00 00 00 00 01", 53, true },
        { "Asus", "00 FF AA 00 00 00 00 00 00 00 00", null, false },
        { "Asus", "00 12 07 00 00 00 00 00 00 00 00", null, false },
        { "AsusQuarters", "00 12 07 00 00 03 00 00 00 00 00", 75, false },
        { "SteelSeries", "00 D2 12 00 00", 85, false },       // Đã ghi lại từ Aerox/Prime.
        { "SteelSeries", "00 D2 92 00 00", 85, true },
        { "SteelSeries", "00 40 FF 00 00", null, false },
        { "SteelSeriesGen2", "00 D2 00 61 00", 97, false },   // Đã ghi lại từ Aerox 3 Gen 2.
        { "Vaxee", "0E A5 0B 01 01 12 00", 90, false },
        { "Corsair", "00 01 02 00 26 02", 55, false },        // Đã ghi lại từ Dark Core RGB Pro SE.
        { "Corsair", "00 01 02 05 00 00", null, false },
        { "HyperX", "00 51 00 00 03 2D 01", 45, true },
        { "AttackSharkX", "03 55 40 01 54", 84, false },      // Đã ghi lại từ Attack Shark X11.
        { "Rapoo", "BB B0 51 00 19 01 63", 99, false },       // Đã ghi lại từ Rapoo VT9 Pro.
        { "Rapoo", "07 10 03 40 06 40 06 01 64 00 00 00 00 00 00 00", 100, false }, // Rapoo VT9.
        { "Rapoo", "07 10 03 40 06 40 06 01 64 00 00 00 00 00 00 00 00 00 00", null, false }, // Chưa nối với chuột.
    };

    public static TheoryData<string, string> InvalidReplies => new()
    {
        { "Page", "00 00 00 02 02 00 83 00 00" },             // Chính lệnh vừa gửi, chưa có trả lời.
        { "Page", "00 A1 00 02 02 00 84 00 64" },
        { "Page", "00 A1 00 02 02 00 83 00 FF" },
        { "Asus", "00 12 08 00 00 35 00 00 00 00 01" },
        { "Asus", "00 12 07 00 00 65 00 00 00 00 00" },
        { "SteelSeries", "00 D2 00 00 00" },
        { "SteelSeries", "00 D2 7F 00 00" },
        { "SteelSeries", "00 61 12 00 00" },
        { "SteelSeriesGen2", "00 D2 00 FF 00" },
        { "Vaxee", "0E A5 10 01 01 12 00" },
        { "Vaxee", "0E A5 0B 01 01 15 00" },
        { "Corsair", "00 01 02 00 E9 03" },
        { "Corsair", "00 00 02 00 26 02" },
        { "HyperX", "00 FF 00 00 03 2D 01" },
        { "AttackSharkX", "03 10 40 01 09" },                 // Mẫu dùng thang khác.
        { "AttackSharkX", "03 55 50 00 54" },
        { "Rapoo", "BB B0 51 00 19 00 63" },
        { "Rapoo", "BB B0 51 00 19 02 7F" },
    };

    private static readonly Dictionary<string, Func<byte[], MouseReply?>> Parsers = new()
    {
        ["Page"] = MouseProtocols.ParsePageCommand,
        ["Asus"] = r => MouseProtocols.ParseAsus(r, 1),
        ["AsusQuarters"] = r => MouseProtocols.ParseAsus(r, 25),
        ["SteelSeries"] = MouseProtocols.ParseSteelSeries,
        ["SteelSeriesGen2"] = MouseProtocols.ParseSteelSeriesGen2,
        ["Vaxee"] = MouseProtocols.ParseVaxee,
        ["Corsair"] = MouseProtocols.ParseCorsair,
        ["HyperX"] = MouseProtocols.ParseHyperXBattery,
        ["AttackSharkX"] = MouseProtocols.ParseAttackSharkX,
        ["Rapoo"] = MouseProtocols.ParseRapoo,
    };

    [Theory]
    [MemberData(nameof(Replies))]
    public void ParsesReply(string protocol, string hex, int? percent, bool isCharging) =>
        Assert.Equal(new MouseReply(percent, isCharging), Parsers[protocol](Bytes(hex)));

    [Theory]
    [MemberData(nameof(InvalidReplies))]
    public void RejectsOtherFrames(string protocol, string hex) => Assert.Null(Parsers[protocol](Bytes(hex)));

    [Fact]
    public void Pulsar_RequestAndReply()
    {
        var request = MouseProtocols.PulsarSonix.Steps[0].Request;
        Assert.Equal(65, request.Length);
        Assert.Equal(0x08 + 0x81 + 0x01, request[63] | (request[64] << 8));
        Assert.Null(MouseProtocols.ParsePulsar(request));

        var reply = (byte[])request.Clone();
        (reply[1], reply[7]) = (0x01, 72);
        Assert.Equal(new MouseReply(72), MouseProtocols.ParsePulsar(reply));
        reply[7] = 0xFF;
        Assert.Equal(MouseReply.Asleep, MouseProtocols.ParsePulsar(reply));
    }

    [Fact]
    public void Mchose_ParsesBothGenerations()
    {
        // Đời cũ: mọi byte sau report ID bị đảo bit.
        byte[] plain = [0x06, 0x37, 0x38, 0x18, 0x40, 0, 0, 0, 0, 0x09, 70, 1];
        byte[] classic = [0x11, .. plain.Select(b => (byte)~b)];
        Assert.Equal(new MouseReply(70, true), MouseProtocols.ParseMchoseClassic(classic));
        Assert.Null(MouseProtocols.ParseMchoseClassic(MouseProtocols.MchoseClassic.Steps[0].Request));

        var modern = new byte[64];
        byte[] start = [0x4D, 0x01, 0x01, 14, 0, 0x09, 0, 0, 0x37, 0x38];
        start.CopyTo(modern, 0);
        (modern[18], modern[20]) = (1, 81);
        modern[22] = modern[2..22].Aggregate((byte)0, (x, b) => (byte)(x ^ b));
        Assert.Equal(new MouseReply(81), MouseProtocols.ParseMchoseNew(modern));
        modern[20] = 80; // Checksum không còn khớp.
        Assert.Null(MouseProtocols.ParseMchoseNew(modern));
    }

    [Fact]
    public void EveryRequest_IsInTheReviewedList()
    {
        // Thêm lệnh mới thì phải thêm vào đây, để không ai lỡ tay gửi một lệnh chưa được kiểm tra.
        string[] reviewed =
        [
            "00000002020083", "001207", "00D2", "0EA50B0101", "11F9", "4D0101000009000008", "0009020F",
            "0046", "0051", "0000088101", "",
        ];
        var sent = MouseCatalog.Dongles.Values.SelectMany(d => d.Protocol.Steps).Select(s => s.Request).Distinct()
            .Select(r => r.Length == 65 ? r[..5] : r.Length == 21 ? r[..2] : r).Select(Convert.ToHexString).Distinct();
        Assert.Equal(reviewed.Order(), sent.Order());
    }

    [Fact]
    public void ListenProtocols_NeverSend() => Assert.All(
        MouseCatalog.Dongles.Values.Where(d => d.Protocol.Transport == HidTransport.Listen),
        d => Assert.All(d.Protocol.Steps, s => Assert.Empty(s.Request)));

    [Fact]
    public void Channels_AreChosenStrictly()
    {
        static HidChannelInfo Channel(int mi, ushort page, ushort usage, ushort input, ushort output, ushort feature = 0) =>
            new($@"\\?\hid#vid_0b05&pid_197f&mi_0{mi}#x", new HidCapabilities(page, usage, input, output, feature));

        Assert.True(MouseProtocols.Asus.IsChannel(Channel(0, 0xFF01, 1, 65, 65)));
        Assert.False(MouseProtocols.Asus.IsChannel(Channel(1, 0xFF01, 1, 65, 65)));
        Assert.False(MouseProtocols.Asus.IsChannel(Channel(0, 0x0001, 2, 65, 65)));
        Assert.True(MouseProtocols.PageCommand.IsChannel(Channel(2, 0xFFFF, 0, 0, 0, 65)));
        Assert.False(MouseProtocols.PageCommand.IsChannel(Channel(2, 0xFFFF, 0, 0, 0, 64)));
        Assert.True(MouseProtocols.SteelSeries.IsChannel(Channel(3, 0xFFC0, 1, 65, 65)));
        Assert.False(MouseProtocols.SteelSeries.IsChannel(Channel(0, 0x0001, 2, 65, 65)));
    }

    [Fact]
    public async Task HyperX_AsksBatteryOnlyWhenAwake()
    {
        var awake = new ScriptedExchange("00 46 00 00 01 01", "00 51 00 00 03 2D 00");
        Assert.Equal(new MouseReply(45), await Read(awake, MouseProtocols.HyperX));

        var asleep = new ScriptedExchange("00 46 00 00 01 00");
        Assert.Equal(MouseReply.Asleep, await Read(asleep, MouseProtocols.HyperX));
        Assert.Equal(1, asleep.Sent);
    }

    [Fact]
    public async Task Corsair_TrustsOnlyTwoEqualReads()
    {
        const string first = "00 01 02 00 26 02", second = "00 01 02 00 E8 03";
        Assert.Equal(new MouseReply(55), await Read(new ScriptedExchange(first, first), MouseProtocols.Corsair));
        Assert.Equal(new MouseReply(100), await Read(new ScriptedExchange(first, second, second), MouseProtocols.Corsair));
        Assert.Null(await Read(new ScriptedExchange(first, second, first, second, first, second), MouseProtocols.Corsair));
        Assert.Null(await Read(new ScriptedExchange(first), MouseProtocols.Corsair));
    }

    [Fact]
    public void Diagnostics_LeaveOutBluetooth()
    {
        var id = new UsbId(0x1532, 0x00C1);
        var channels = new[] { new HidChannelInfo(@"\\?\hid#vid_1532&pid_00c1&mi_00#7&serial", new HidCapabilities(1, 2, 9, 0, 91)) }
            .ToLookup(_ => id);
        var text = HidDiagnostics.Format("1.2.0", "10.0", [
            Core.Battery.BatteryReading.FromPercent("bt:001122334455", "Tai nghe của An", "X", 50, true, true),
            Core.Battery.BatteryReading.Unavailable("hid:1532:00C1", "Razer Viper V3 Pro", "X", null, "Chuột đang ngủ"),
        ], [new HidDeviceInfo(id, "Razer Viper V3 Pro", [])], channels);

        Assert.Contains("1532:00C1 Razer Viper V3 Pro: không đọc được. Chuột đang ngủ", text);
        Assert.Contains("mi_00 0001:0002 9/0/91", text);
        Assert.DoesNotContain("An", text);
        Assert.DoesNotContain("0011", text);
        Assert.DoesNotContain("serial", text);
    }

    private static Task<MouseReply?> Read(IHidExchange exchange, MouseProtocol protocol) =>
        MouseBatteryReader.ReadAsync(exchange, protocol, CancellationToken.None);

    private static byte[] Bytes(string hex) => Convert.FromHexString(hex.Replace(" ", ""));

    /// <summary>Trả lời lần lượt theo kịch bản; hết kịch bản thì im lặng.</summary>
    private sealed class ScriptedExchange(params string[] replies) : IHidExchange
    {
        public int Sent { get; private set; }

        public Task<byte[]?> SendAsync(byte[] request, Func<byte[], bool> isReply, CancellationToken cancellationToken)
        {
            var reply = Sent < replies.Length ? Bytes(replies[Sent]) : null;
            Sent++;
            return Task.FromResult(reply is not null && isReply(reply) ? reply : null);
        }
    }
}
