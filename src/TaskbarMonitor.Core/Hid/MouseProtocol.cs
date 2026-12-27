using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Hid;

/// <summary>Cách trao đổi với dongle.</summary>
internal enum HidTransport
{
    /// <summary>Gửi một gói rồi chờ dongle gửi gói trả lời.</summary>
    Output,

    /// <summary>Gửi bằng feature report rồi tự hỏi lại tới khi có trả lời.</summary>
    Feature,

    /// <summary>Không gửi gì, chỉ nghe gói mà chuột tự phát.</summary>
    Listen,
}

/// <summary>Kết quả của một bước hỏi. Percent = null nghĩa là dongle trả lời rằng chuột không có mặt.</summary>
internal readonly record struct MouseReply(int? Percent, bool IsCharging = false, bool IsContinue = false)
{
    /// <summary>Dongle trả lời, nhưng chuột đang ngủ hoặc đã tắt.</summary>
    public static readonly MouseReply Asleep = new(null);

    /// <summary>Chuột đang thức, được hỏi bước tiếp theo.</summary>
    public static readonly MouseReply Continue = new(null, IsContinue: true);

    /// <summary>Số ngoài 0-100 không phải mức pin. Số 0 khi không sạc là dongle trả lời thay cho chuột đã tắt.</summary>
    public static MouseReply? FromLevel(int percent, bool isCharging) => percent switch
    {
        < 0 or > 100 => null,
        0 => Asleep,
        _ => new MouseReply(percent, isCharging),
    };
}

/// <param name="Request">Lệnh đọc, gồm cả byte report ID ở đầu. Rỗng nếu chỉ nghe.</param>
/// <param name="Parse">Trả về null nếu gói nhận được không phải trả lời cho lệnh này.</param>
internal sealed record MouseStep(byte[] Request, Func<byte[], MouseReply?> Parse);

/// <param name="IsChannel">Chốt an toàn: chỉ gửi lệnh vào kênh HID thỏa điều kiện này.</param>
internal sealed record MouseProtocol(
    string Brand, HidTransport Transport, Func<HidChannelInfo, bool> IsChannel, params MouseStep[] Steps)
{
    /// <summary>Thời gian chờ một gói trả lời (Output, Listen).</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMilliseconds(700);

    /// <summary>Khoảng nghỉ trước mỗi lần hỏi lại (Feature).</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(60);

    public int Polls { get; init; } = 5;
    public int Attempts { get; init; } = 2;

    /// <summary>Dùng khi gói trả lời không đủ dấu hiệu nhận biết: chỉ tin khi hai lần đọc giống nhau.</summary>
    public bool NeedsTwoEqualReads { get; init; }

    public string? Note { get; init; }
}

internal static class MouseBatteryReader
{
    private const int MaxConfirmations = 3;

    /// <returns>null nếu không có trả lời dùng được.</returns>
    public static async Task<MouseReply?> ReadAsync(
        IHidExchange exchange, MouseProtocol protocol, CancellationToken cancellationToken)
    {
        MouseReply? result = null;
        foreach (var step in protocol.Steps)
        {
            result = await AskAsync(exchange, step, cancellationToken);
            for (var i = 0; protocol.NeedsTwoEqualReads && result?.Percent is not null; i++)
            {
                var again = await AskAsync(exchange, step, cancellationToken);
                if (again == result)
                {
                    break;
                }

                result = i < MaxConfirmations ? again : null;
            }

            if (result is not { IsContinue: true })
            {
                return result;
            }
        }

        return result;
    }

    private static async Task<MouseReply?> AskAsync(
        IHidExchange exchange, MouseStep step, CancellationToken cancellationToken)
    {
        var reply = await exchange.SendAsync(step.Request, r => step.Parse(r) is not null, cancellationToken);
        return reply is null ? null : step.Parse(reply);
    }
}
