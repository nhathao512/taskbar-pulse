namespace TaskbarMonitor.Core.Hid;

/// <summary>
/// Tạo lệnh và giải mã trả lời pin của chuột ATK/VXE đời mới (usage page 0xFF05).
/// Tự viết theo mô tả giao thức của hai dự án độc lập:
/// https://github.com/NasirA1991/atk-control/blob/HEAD/docs/PROTOCOL.md
/// https://github.com/cobanov/atkctl/blob/HEAD/docs/PROTOCOL.md
/// CẢNH BÁO: ở đời cũ (usage page 0xFF02), số lệnh 0x07 là GHI EEPROM. Không dùng class này cho đời cũ.
/// </summary>
public static class AtkBatteryProtocol
{
    public const ushort UsagePage = 0xFF05;
    public const ushort Usage = 0x0001;
    public const int ReportLength = 64;

    private const byte ReportId = 0x08;
    private const byte CommandClass = 0x72;
    private const byte MouseBehindReceiver = 0x01;
    private const byte ReadBattery = 0x07;
    private const byte ReadCharging = 0x0F;

    /// <param name="isOnCable">Cắm dây thì hỏi thẳng chuột; qua dongle thì nhờ dongle chuyển lời.</param>
    public static byte[] CreateBatteryRequest(bool isOnCable = false) => CreateRequest(ReadBattery, isOnCable);

    public static byte[] CreateChargingRequest(bool isOnCable = false) => CreateRequest(ReadCharging, isOnCable);

    private static byte[] CreateRequest(byte command, bool isOnCable)
    {
        var frame = new byte[ReportLength];
        frame[0] = ReportId;
        frame[2] = CommandClass;
        frame[3] = 2; // Độ dài tham số.
        frame[5] = isOnCable ? (byte)0 : MouseBehindReceiver;
        frame[6] = command;
        frame[7] = 1; // Độ dài dữ liệu chờ nhận.

        // Checksum: byte cuối của tổng từ byte 2 trở đi.
        frame[1] = (byte)frame.Skip(2).Sum(b => b);
        return frame;
    }

    /// <summary>Trả về % pin, hoặc null nếu gói này không phải trả lời hợp lệ cho lệnh hỏi pin.</summary>
    public static int? ParseBatteryReply(ReadOnlySpan<byte> report)
    {
        // Chuột đang chạy thì không thể 0%; coi 0 là "chưa có số liệu".
        return ParseReply(report, ReadBattery) is { } percent and >= 1 and <= 100 ? percent : null;
    }

    /// <summary>Trả về null nếu gói này không phải trả lời hợp lệ cho lệnh hỏi trạng thái sạc.</summary>
    public static bool? ParseChargingReply(ReadOnlySpan<byte> report) =>
        ParseReply(report, ReadCharging) is { } state ? state == 1 : null;

    private static byte? ParseReply(ReadOnlySpan<byte> report, byte command)
    {
        // 08 72 <trạng thái: 0 = tốt> <số thứ tự> <đích> <lệnh> <độ dài> <giá trị> ...
        if (report.Length < 8 || report[0] != ReportId || report[1] != CommandClass
            || report[2] != 0 || report[5] != command || report[6] < 1)
        {
            return null;
        }

        return report[7];
    }
}
