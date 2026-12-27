namespace TaskbarMonitor.Core.Hid;

/// <summary>
/// Hỏi pin chuột dùng chip CompX đời cũ (usage page 0xFF02, gói 17 byte): VXE, VGN, LAMZU, một số ATK.
/// Tự viết theo mô tả giao thức của các dự án độc lập:
/// https://github.com/lavandiI/lamzu-battery
/// https://github.com/NasirA1991/atk-control/blob/HEAD/docs/PROTOCOL.md
/// CẢNH BÁO: ở giao thức này 0x04 là ĐỌC pin, còn 0x07 là GHI EEPROM.
/// </summary>
public static class CompxBatteryProtocol
{
    public const ushort UsagePage = 0xFF02;
    public const ushort Usage = 0x0002;
    public const int ReportLength = 17;

    private const byte ReportId = 0x08;
    private const byte ReadBattery = 0x04;
    private const byte ChecksumTotal = 0x55; // Tổng cả gói, kể cả byte cuối, phải bằng 0x55.

    public static byte[] CreateBatteryRequest()
    {
        var frame = new byte[ReportLength];
        frame[0] = ReportId;
        frame[1] = ReadBattery;
        frame[^1] = unchecked((byte)(ChecksumTotal - Sum(frame)));
        return frame;
    }

    /// <summary>Trả về % pin và trạng thái sạc, hoặc null nếu gói này không phải trả lời hợp lệ cho lệnh hỏi pin.</summary>
    public static (int Percent, bool IsCharging)? ParseBatteryReply(ReadOnlySpan<byte> report)
    {
        // 08 04 <trạng thái: 0 = tốt> 00 00 <độ dài> <% pin> <đang sạc> <điện áp> ... <checksum>
        if (report.Length != ReportLength || report[0] != ReportId || report[1] != ReadBattery
            || report[2] != 0 || report[5] < 1 || Sum(report) != ChecksumTotal)
        {
            return null;
        }

        return report[6] is >= 1 and <= 100 ? (report[6], report[7] == 1) : null;
    }

    private static byte Sum(ReadOnlySpan<byte> bytes)
    {
        byte sum = 0;
        foreach (var value in bytes)
        {
            sum = unchecked((byte)(sum + value));
        }

        return sum;
    }
}
