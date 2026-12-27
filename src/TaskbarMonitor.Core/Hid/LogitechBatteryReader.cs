using System.Text;
using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Hid;

/// <param name="Percent">null khi thiết bị trả lời nhưng không cho biết phần trăm.</param>
public sealed record LogitechDevice(string? Name, int? Percent, bool IsCharging, bool IsEstimated);

/// <summary>
/// Hỏi pin qua HID++ 2.0, giao thức của Logitech. Mỗi khả năng của thiết bị là một "feature" có mã cố định,
/// nhưng vị trí (index) khác nhau theo từng máy, nên phải hỏi index trước rồi mới gọi được.
/// Mọi lệnh ở đây đều là lệnh đọc. Tham khảo mô tả giao thức:
/// https://github.com/pwr-Solaar/Solaar và https://github.com/ryan-mant/AreYouLowBattery
/// </summary>
internal sealed class LogitechBatteryReader(IHidExchange exchange)
{
    public const ushort UsagePage = 0xFF00;
    public const ushort Usage = 0x0002;
    public const int ReportLength = 20;

    private const byte LongReport = 0x11;
    private const byte ErrorMarker = 0xFF;
    private const byte SoftwareId = 0x0A; // Phân biệt trả lời cho app này với trả lời cho G HUB.
    private const byte RootFeature = 0x00;

    private const ushort DeviceName = 0x0005;
    private const ushort BatteryStatus = 0x1000;
    private const ushort BatteryVoltage = 0x1001;
    private const ushort UnifiedBattery = 0x1004;

    // Đường xả gần đúng của pin Li-Po: (mV, %), từ cao xuống thấp.
    private static readonly (int Millivolts, int Percent)[] VoltageCurve =
    [
        (4180, 100), (4100, 90), (4020, 80), (3950, 70), (3880, 60), (3820, 50),
        (3770, 40), (3730, 30), (3680, 20), (3600, 10), (3500, 0),
    ];

    /// <param name="slot">Vị trí ghép đôi trên đầu thu, từ 1 đến 6.</param>
    /// <returns>null nếu không có thiết bị nào trả lời ở vị trí này.</returns>
    public async Task<LogitechDevice?> ReadAsync(byte slot, CancellationToken cancellationToken)
    {
        // Không trả lời câu hỏi đầu tiên nghĩa là chỗ trống, đang ngủ hoặc đã tắt: khỏi hỏi tiếp.
        if (await FindFeatureAsync(slot, UnifiedBattery, cancellationToken) is not { } unified)
        {
            return null;
        }

        var name = await ReadNameAsync(slot, cancellationToken);

        if (unified != 0)
        {
            var data = await CallAsync(slot, unified, function: 1, cancellationToken);
            return new LogitechDevice(name, ToPercent(data?[4]), data?[6] is 1 or 2 or 3, IsEstimated: false);
        }

        if (await FindFeatureAsync(slot, BatteryStatus, cancellationToken) is { } status and not 0)
        {
            var data = await CallAsync(slot, status, function: 0, cancellationToken);
            return new LogitechDevice(name, ToPercent(data?[4]), data?[6] is 1 or 2 or 3 or 4, IsEstimated: false);
        }

        if (await FindFeatureAsync(slot, BatteryVoltage, cancellationToken) is { } voltage and not 0)
        {
            var data = await CallAsync(slot, voltage, function: 0, cancellationToken);
            return new LogitechDevice(
                name, data is null ? null : EstimatePercent((data[4] << 8) | data[5]), (data?[6] & 0x80) > 0, IsEstimated: true);
        }

        return new LogitechDevice(name, null, IsCharging: false, IsEstimated: false);
    }

    internal static int? EstimatePercent(int millivolts)
    {
        // Ngoài khoảng của một viên pin Li-Po thật thì coi là dữ liệu sai.
        if (millivolts is < 3000 or > 4500)
        {
            return null;
        }

        if (millivolts >= VoltageCurve[0].Millivolts)
        {
            return 100;
        }

        for (var i = 1; i < VoltageCurve.Length; i++)
        {
            var (high, highPercent) = VoltageCurve[i - 1];
            var (low, lowPercent) = VoltageCurve[i];
            if (millivolts >= low)
            {
                return lowPercent + ((highPercent - lowPercent) * (millivolts - low) / (high - low));
            }
        }

        return 0;
    }

    /// <summary>0 = thiết bị không có feature này; null = không trả lời.</summary>
    private async Task<byte?> FindFeatureAsync(byte slot, ushort feature, CancellationToken cancellationToken)
    {
        var request = CreateRequest(slot, RootFeature, function: 0, (byte)(feature >> 8), (byte)feature);
        var reply = await exchange.SendAsync(request, r => IsReply(request, r) || IsError(request, r), cancellationToken);
        return reply is null ? null : IsError(request, reply) ? (byte)0 : reply[4];
    }

    private async Task<string?> ReadNameAsync(byte slot, CancellationToken cancellationToken)
    {
        if (await FindFeatureAsync(slot, DeviceName, cancellationToken) is not ({ } index and not 0)
            || await CallAsync(slot, index, function: 0, cancellationToken) is not { } header
            || header[4] is 0 or > 64)
        {
            return null;
        }

        var bytes = new List<byte>();
        while (bytes.Count < header[4])
        {
            if (await CallAsync(slot, index, function: 1, cancellationToken, (byte)bytes.Count) is not { } part)
            {
                return null;
            }

            bytes.AddRange(part.Skip(4).Take(header[4] - bytes.Count));
        }

        var name = Encoding.ASCII.GetString([.. bytes]).Trim('\0', ' ');
        return name.Length > 0 && !name.Any(char.IsControl) ? name : null;
    }

    private async Task<byte[]?> CallAsync(
        byte slot, byte featureIndex, byte function, CancellationToken cancellationToken, byte parameter = 0)
    {
        var request = CreateRequest(slot, featureIndex, function, parameter);
        var reply = await exchange.SendAsync(request, r => IsReply(request, r) || IsError(request, r), cancellationToken);
        return reply is null || IsError(request, reply) ? null : reply;
    }

    private static byte[] CreateRequest(byte slot, byte featureIndex, byte function, byte first = 0, byte second = 0)
    {
        var frame = new byte[ReportLength];
        (frame[0], frame[1], frame[2], frame[3], frame[4], frame[5]) =
            (LongReport, slot, featureIndex, (byte)((function << 4) | SoftwareId), first, second);
        return frame;
    }

    private static bool IsReply(byte[] request, byte[] reply) =>
        reply.Length == ReportLength && reply.AsSpan(0, 4).SequenceEqual(request.AsSpan(0, 4));

    private static bool IsError(byte[] request, byte[] reply) =>
        reply.Length == ReportLength && reply[0] == LongReport && reply[1] == request[1]
        && reply[2] == ErrorMarker && reply[3] == request[2] && reply[4] == request[3];

    private static int? ToPercent(byte? value) => value is >= 1 and <= 100 ? value : null;
}
