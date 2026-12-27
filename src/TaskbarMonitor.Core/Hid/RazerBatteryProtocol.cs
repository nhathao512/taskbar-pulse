namespace TaskbarMonitor.Core.Hid;

/// <summary>
/// Tạo lệnh và giải mã trả lời pin của chuột Razer. Gói 90 byte, Windows thêm một byte report ID (0) ở đầu.
/// Tự viết theo mô tả định dạng gói của https://github.com/openrazer/openrazer
/// </summary>
public static class RazerBatteryProtocol
{
    public const int ReportLength = 91;

    private const byte PowerCommands = 0x07;
    private const byte ReadBattery = 0x80; // Bit 0x80 đánh dấu lệnh đọc.
    private const byte Success = 0x02;
    private const int Checksum = 89;

    /// <param name="transactionId">Mã đi kèm lệnh, khác nhau tùy đời chuột.</param>
    public static byte[] CreateBatteryRequest(byte transactionId)
    {
        var frame = new byte[ReportLength];
        frame[2] = transactionId;
        frame[6] = 2; // Độ dài dữ liệu.
        frame[7] = PowerCommands;
        frame[8] = ReadBattery;
        frame[Checksum] = CalculateChecksum(frame);
        return frame;
    }

    /// <summary>Trả về % pin, hoặc null nếu chuột chưa trả lời xong hay trả lời lỗi.</summary>
    public static int? ParseBatteryReply(ReadOnlySpan<byte> report)
    {
        if (report.Length != ReportLength || report[1] != Success || report[7] != PowerCommands
            || report[8] != ReadBattery || report[Checksum] != CalculateChecksum(report))
        {
            return null;
        }

        // Pin được báo theo thang 0-255. Chuột đang ngủ thường báo 0, coi là chưa có số liệu.
        var level = report[10];
        return level == 0 ? null : Math.Max(1, (int)Math.Round(level * 100 / 255.0));
    }

    // XOR các byte từ "số gói còn lại" tới hết dữ liệu.
    private static byte CalculateChecksum(ReadOnlySpan<byte> frame)
    {
        byte result = 0;
        foreach (var value in frame[3..Checksum])
        {
            result ^= value;
        }

        return result;
    }
}
