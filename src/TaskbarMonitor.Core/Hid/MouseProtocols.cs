using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Hid;

/// <summary>
/// Lệnh đọc pin của từng hãng. Mọi lệnh ở đây chỉ đọc. Vị trí byte tính cả report ID ở đầu gói.
/// Tự viết theo mô tả giao thức; mỗi lệnh có ít nhất hai dự án độc lập xác nhận:
/// https://github.com/qu1ncky/BatteryTray, https://github.com/battery-hub/battery-hub,
/// https://github.com/hitzjano/BatteryWidget, https://github.com/ryanlewis/mousebatt,
/// https://github.com/yurtemre7/steel-mouse, https://github.com/HifumiDaisuki01/MchoseBatteryTray,
/// https://github.com/BillyNeverDies/rog-mouse-battery, https://github.com/tonythewizard/attack-shark-x11-battery
/// </summary>
internal static class MouseProtocols
{
    /// <summary>Glorious, LAMZU đời mới, WLmouse, Attack Shark R, MCHOSE A5: cùng một nền tảng phần cứng.</summary>
    public static readonly MouseProtocol PageCommand = new(
        "Page command", HidTransport.Feature,
        c => c.IsVendorChannel && c.Capabilities.FeatureLength == 65,
        new MouseStep([0x00, 0x00, 0x00, 0x02, 0x02, 0x00, 0x83], ParsePageCommand));

    public static readonly MouseProtocol Asus = new(
        "ASUS ROG", HidTransport.Output, IsAsusChannel, new MouseStep([0x00, 0x12, 0x07], r => ParseAsus(r, scale: 1)));

    public static readonly MouseProtocol AsusQuarters = new(
        "ASUS ROG", HidTransport.Output, IsAsusChannel, new MouseStep([0x00, 0x12, 0x07], r => ParseAsus(r, scale: 25)))
    {
        Note = "chuột chỉ báo theo nấc 25%",
    };

    public static readonly MouseProtocol SteelSeries = new(
        "SteelSeries", HidTransport.Output, IsSteelSeriesChannel, new MouseStep([0x00, 0xD2], ParseSteelSeries))
    {
        Note = "chuột chỉ báo theo nấc 5%",
    };

    public static readonly MouseProtocol SteelSeriesGen2 = new(
        "SteelSeries", HidTransport.Output, IsSteelSeriesChannel, new MouseStep([0x00, 0xD2], ParseSteelSeriesGen2));

    public static readonly MouseProtocol Vaxee = new(
        "VAXEE", HidTransport.Feature,
        c => c.Capabilities is { UsagePage: 0xFF05, Usage: 0x0001, FeatureLength: >= 64 },
        new MouseStep([0x0E, 0xA5, 0x0B, 0x01, 0x01], ParseVaxee))
    {
        PollInterval = TimeSpan.FromMilliseconds(100),
        Note = "chuột chỉ báo theo nấc 5%",
    };

    public static readonly MouseProtocol PulsarSonix = new(
        "Pulsar", HidTransport.Feature,
        c => c.Capabilities is { UsagePage: 0xFFFF, Usage: 0x0001, FeatureLength: 65 },
        new MouseStep(CreatePulsarRequest(), ParsePulsar))
    {
        Polls = 8,
    };

    public static readonly MouseProtocol MchoseClassic = new(
        "MCHOSE", HidTransport.Feature,
        c => c.Capabilities is { UsagePage: 0xFF01, Usage: 0x0001, FeatureLength: >= 21 },
        new MouseStep(CreateMchoseClassicRequest(), ParseMchoseClassic))
    {
        // Gói này phải gửi lại trước mỗi lần đọc, và có thể bị đọc trúng lúc đang ghi dở.
        Attempts = 6,
        Polls = 1,
        PollInterval = TimeSpan.FromMilliseconds(100),
        NeedsTwoEqualReads = true,
    };

    public static readonly MouseProtocol MchoseNew = new(
        "MCHOSE", HidTransport.Output,
        c => c.Capabilities is { UsagePage: 0xFF01, Usage: 0x0001, OutputLength: >= 64, InputLength: >= 23 },
        new MouseStep([0x4D, 0x01, 0x01, 0x00, 0x00, 0x09, 0x00, 0x00, 0x08], ParseMchoseNew))
    {
        Timeout = TimeSpan.FromMilliseconds(1500),
    };

    public static readonly MouseProtocol Corsair = new(
        "Corsair Slipstream", HidTransport.Output,
        c => c.Capabilities is { UsagePage: 0xFF42, Usage: 0x0001, OutputLength: 65, InputLength: 65 },
        new MouseStep([0x00, 0x09, 0x02, 0x0F], ParseCorsair))
    {
        NeedsTwoEqualReads = true, // Trả lời không ghi nó thuộc lệnh nào, mà iCUE cũng dùng kênh này.
    };

    public static readonly MouseProtocol HyperX = new(
        "HyperX", HidTransport.Output,
        c => c.IsInterface(2) && c.Capabilities is { UsagePage: 0xFF00, Usage: 0x0001, OutputLength: 65, InputLength: 65 },
        new MouseStep([0x00, 0x46], ParseHyperXConnection),
        new MouseStep([0x00, 0x51], ParseHyperXBattery));

    public static readonly MouseProtocol AttackSharkX = new(
        "Attack Shark", HidTransport.Listen,
        c => c.Capabilities is { UsagePage: 0x000A, Usage: 0x0000, InputLength: >= 5 },
        new MouseStep([], ParseAttackSharkX))
    {
        Timeout = TimeSpan.FromSeconds(5), // Chuột đang thức thì tự báo 2 giây một lần.
        Attempts = 1,
    };

    public static readonly MouseProtocol Rapoo = new(
        "Rapoo", HidTransport.Listen,
        c => c.Capabilities is { UsagePage: 0xFF00, Usage: 0x0002, InputLength: >= 7 and <= 64 },
        new MouseStep([], ParseRapoo))
    {
        Timeout = TimeSpan.FromSeconds(8), // Tùy mẫu, chuột tự báo 3 đến 10 giây một lần.
        Attempts = 1,
    };

    // 00 <A1 xong | A4 không thấy chuột> 00 02 <độ dài> 00 83 <1 = đang sạc> <%>
    internal static MouseReply? ParsePageCommand(byte[] r)
    {
        if (r.Length < 9 || r[5] != 0x00 || r[6] != 0x83)
        {
            return null;
        }

        return r[1] switch
        {
            0xA1 when r[4] >= 2 => MouseReply.FromLevel(r[8], r[7] == 1),
            0xA4 => MouseReply.Asleep,
            _ => null, // Chưa xong: đọc lại vẫn thấy chính lệnh vừa gửi.
        };
    }

    // 00 12 07 .. .. <mức> .. .. .. .. <đang sạc>; FF AA = chuột đang ngủ
    internal static MouseReply? ParseAsus(byte[] r, int scale)
    {
        if (r is [_, 0xFF, 0xAA, ..])
        {
            return MouseReply.Asleep;
        }

        return r.Length >= 11 && r[1] == 0x12 && r[2] == 0x07 ? MouseReply.FromLevel(r[5] * scale, r[10] != 0) : null;
    }

    // 00 D2 <bit 7 = đang sạc, còn lại = nấc 5%, bắt đầu từ 1>; 40 FF = không thấy chuột
    internal static MouseReply? ParseSteelSeries(byte[] r)
    {
        if (r is [_, 0x40, 0xFF, ..])
        {
            return MouseReply.Asleep;
        }

        return r is [_, 0xD2, var level, ..] && (level & 0x7F) != 0
            ? MouseReply.FromLevel(((level & 0x7F) - 1) * 5, (level & 0x80) != 0) : null;
    }

    // 00 D2 <đang sạc> <%>
    internal static MouseReply? ParseSteelSeriesGen2(byte[] r)
    {
        if (r is [_, 0x40, 0xFF, ..])
        {
            return MouseReply.Asleep;
        }

        return r is [_, 0xD2, <= 1, var level, ..] ? MouseReply.FromLevel(level, r[2] == 1) : null;
    }

    // 0E A5 0B .. 01 <nấc 5%, từ 0 đến 20>
    internal static MouseReply? ParseVaxee(byte[] r) =>
        r is [0x0E, 0xA5, 0x0B, _, 0x01, var steps, ..] ? MouseReply.FromLevel(steps * 5, isCharging: false) : null;

    // 00 <01 xong | 02 đang chờ | 05 không có chuột> 08 81 01 .. .. <%>
    internal static MouseReply? ParsePulsar(byte[] r)
    {
        if (r.Length < 65 || r[2] != 0x08 || r[3] != 0x81)
        {
            return null;
        }

        return r[1] switch
        {
            0x01 when r[7] == 0xFF => MouseReply.Asleep,
            0x01 => MouseReply.FromLevel(r[7], isCharging: false),
            0x05 => MouseReply.Asleep,
            _ => null,
        };
    }

    // 11 F9, sau đó mọi byte đều bị đảo bit: hãng(2) mẫu(2) firmware(4) cờ <%> <đang sạc>
    internal static MouseReply? ParseMchoseClassic(byte[] r)
    {
        if (r.Length < 13 || r[0] != 0x11 || r[1] != 0xF9)
        {
            return null;
        }

        var vendor = (ushort)~(r[2] | (r[3] << 8));
        return vendor is 0x5253 or 0x3837 or 0x41E4
            ? MouseReply.FromLevel((byte)~r[11], (byte)~r[12] == 1) : null;
    }

    // 4D 01 .. <độ dài> 00 09 00 00 <dữ liệu: hãng(2) .. [10] kết nối [11] đang sạc [12] %> <xor>
    internal static MouseReply? ParseMchoseNew(byte[] r)
    {
        const int dataStart = 8;
        if (r.Length < dataStart + 1 || r[0] != 0x4D || r[1] != 0x01 || r[4] != 0x00 || r[5] != 0x09)
        {
            return null;
        }

        var end = dataStart + r[3];
        if (r[3] < 14 || end >= r.Length || r[end] != r[2..end].Aggregate((byte)0, (x, b) => (byte)(x ^ b))
            || r[dataStart] != 0x37 || r[dataStart + 1] != 0x38)
        {
            return null;
        }

        return r[dataStart + 10] == 0 ? MouseReply.Asleep
            : MouseReply.FromLevel(r[dataStart + 12], r[dataStart + 11] == 1);
    }

    // 00 01 02 <0 = tốt, 5 = không có thiết bị> <pin tính bằng phần nghìn, 2 byte>
    internal static MouseReply? ParseCorsair(byte[] r)
    {
        if (r.Length < 6 || r[1] != 0x01 || r[2] != 0x02)
        {
            return null;
        }

        var tenths = r[4] | (r[5] << 8);
        return r[3] switch
        {
            0x00 when tenths is >= 10 and <= 1000 => MouseReply.FromLevel((tenths + 5) / 10, isCharging: false),
            0x05 => MouseReply.Asleep,
            _ => null,
        };
    }

    // 00 46 00 00 01 <1 = chuột đang thức>
    internal static MouseReply? ParseHyperXConnection(byte[] r) => r switch
    {
        [_, 0x46, 0, 0, 1, 1, ..] => MouseReply.Continue,
        [_, 0x46, 0, 0, 1, 0, ..] => MouseReply.Asleep,
        _ => null,
    };

    // 00 51 00 00 .. <%> <1 = đang sạc>
    internal static MouseReply? ParseHyperXBattery(byte[] r) =>
        r is [_, 0x51, 0, 0, _, var level, var state, ..] ? MouseReply.FromLevel(level, state == 1) : null;

    // 03 <mã mẫu> 40 <3 = đang sạc> <%>. Chỉ nhận X11 (55) và X8 Plus (06): mẫu khác có thể dùng thang khác.
    internal static MouseReply? ParseAttackSharkX(byte[] r) =>
        r is [0x03, 0x55 or 0x06, 0x40, var state, var level, ..] ? MouseReply.FromLevel(level, state == 3) : null;

    internal static MouseReply? ParseRapoo(byte[] r)
    {
        // Đời cũ: BB B0 .. .. .. <1 dùng pin, 2 đang sạc> <%>
        if (r is [0xBB, 0xB0, _, _, _, 1 or 2, var oldLevel, ..])
        {
            return oldLevel == 0 ? null : MouseReply.FromLevel(oldLevel, r[5] == 2);
        }

        // Đời mới: 07 <4 bit thấp = kiểu kết nối, 0 là dongle> .. <1 dùng pin, 2-3 đang sạc> <%>
        if (r.Length < 9 || r[0] != 0x07 || (r[1] & 0x0F) != 0 || r[7] is not (1 or 2 or 3) || r[8] == 0)
        {
            return null;
        }

        var isUnlinked = r.Length >= 19 && (r[18] & 0x80) == 0;
        return isUnlinked ? MouseReply.Asleep : MouseReply.FromLevel(r[8], r[7] != 1);
    }

    private static bool IsAsusChannel(HidChannelInfo c) =>
        c.IsVendorChannel && c.IsInterface(0) && c.Capabilities is { OutputLength: 65, InputLength: 65 };

    private static bool IsSteelSeriesChannel(HidChannelInfo c) =>
        c.IsVendorChannel && c.IsInterface(3) && c.Capabilities is { OutputLength: >= 3, InputLength: >= 4 };

    private static byte[] CreatePulsarRequest()
    {
        var frame = new byte[65];
        (frame[2], frame[3], frame[4]) = (0x08, 0x81, 0x01);
        var sum = frame.Sum(b => b);
        (frame[63], frame[64]) = ((byte)sum, (byte)(sum >> 8));
        return frame;
    }

    private static byte[] CreateMchoseClassicRequest()
    {
        var frame = new byte[21];
        Array.Fill(frame, (byte)0xFF);
        (frame[0], frame[1]) = (0x11, 0xF9); // F9 là lệnh đọc trạng thái 06 sau khi đảo bit.
        return frame;
    }
}
