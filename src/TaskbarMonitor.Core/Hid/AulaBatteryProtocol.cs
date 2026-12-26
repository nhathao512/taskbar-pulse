namespace TaskbarMonitor.Core.Hid;

/// <param name="IsPowered">true khi bàn phím báo đang có nguồn ngoài (cắm dây sạc).</param>
public readonly record struct AulaBattery(int Percent, bool IsPowered);

/// <summary>
/// Tạo lệnh và giải mã trả lời pin của AULA F75 qua dongle 2.4GHz.
/// Tự viết theo mô tả giao thức của các dự án độc lập:
/// https://github.com/sherrys8/AulaBattery
/// https://github.com/azapc/omarchy-aula-f75-battery
/// https://github.com/fried0onion/OpenAula-F75
/// CẢNH BÁO: 0x4A là lệnh ĐỌC; 0x0A (không có bit 0x40) là lệnh GHI. Không gửi 0x0A.
/// </summary>
public static class AulaBatteryProtocol
{
    public const ushort UsagePage = 0xFF02;
    public const ushort Usage = 0x0002;
    public const int ReportLength = 20;

    private const byte ReportId = 0x13;
    private const byte ReadBattery = 0x4A;
    private const byte PoweredFlag = 0x10;

    /// <summary>Lệnh duy nhất app gửi tới bàn phím: hỏi mức pin.</summary>
    public static byte[] CreateBatteryRequest()
    {
        var frame = new byte[ReportLength];
        frame[0] = ReportId;
        frame[1] = ReadBattery;
        frame[2] = 1; // Tổng số gói.
        frame[^1] = Checksum(frame);
        return frame;
    }

    /// <summary>Trả về null nếu gói này không phải trả lời hợp lệ cho lệnh hỏi pin.</summary>
    public static AulaBattery? ParseBatteryReply(ReadOnlySpan<byte> report)
    {
        // 13 4A <tổng gói> <thứ tự gói> <độ dài> <% pin> <cờ nguồn> ... <checksum>
        if (report.Length < ReportLength || report[0] != ReportId || report[1] != ReadBattery
            || report[3] != 0 || (report[4] & 0x0F) < 2 || report[ReportLength - 1] != Checksum(report))
        {
            return null;
        }

        // Bàn phím đang chạy thì không thể 0%; coi 0 là "chưa có số liệu".
        return report[5] is >= 1 and <= 100
            ? new AulaBattery(report[5], (report[6] & PoweredFlag) != 0) : null;
    }

    private static byte Checksum(ReadOnlySpan<byte> frame)
    {
        byte sum = 0;
        foreach (var value in frame[..(ReportLength - 1)])
        {
            sum += value; // byte tự quay vòng khi vượt 255, đúng như checksum cần.
        }

        return sum;
    }
}
