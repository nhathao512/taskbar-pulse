namespace TaskbarMonitor.Core.Native;

internal static class HidFrame
{
    /// <summary>Thêm số 0 vào cuối cho đủ kích thước gói.</summary>
    public static byte[] Pad(byte[] frame, int length)
    {
        if (frame.Length >= length)
        {
            return frame;
        }

        var padded = new byte[length];
        frame.CopyTo(padded, 0);
        return padded;
    }
}

/// <summary>Gửi một gói và chờ đúng trả lời của nó. Là interface để test giả lập được thiết bị.</summary>
internal interface IHidExchange
{
    /// <returns>null nếu thiết bị không trả lời kịp.</returns>
    Task<byte[]?> SendAsync(byte[] request, Func<byte[], bool> isReply, CancellationToken cancellationToken);
}

/// <summary>
/// Kết nối tới một kênh HID thật. Windows đòi gói gửi và gói nhận đúng kích thước của kênh;
/// không truyền kích thước thì hiểu là cả hai bằng kích thước của lệnh.
/// </summary>
internal sealed class HidExchange(
    string path, TimeSpan replyTimeout, int maxAttempts, int? outputLength = null, int? inputLength = null) : IHidExchange, IAsyncDisposable
{
    private readonly FileStream _stream = HidChannel.Open(path);

    public async Task<byte[]?> SendAsync(byte[] request, Func<byte[], bool> isReply, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(replyTimeout);
            try
            {
                // Lệnh rỗng: chỉ nghe, không gửi gì.
                if (request.Length > 0)
                {
                    await _stream.WriteAsync(HidFrame.Pad(request, outputLength ?? request.Length), timeout.Token);
                }

                while (true)
                {
                    // Thiết bị cũng gửi các gói khác, nên bỏ qua tới khi gặp đúng trả lời.
                    var buffer = new byte[inputLength ?? request.Length];
                    var length = await _stream.ReadAsync(buffer, timeout.Token);
                    var report = buffer[..length];
                    if (isReply(report))
                    {
                        return report;
                    }
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Hết giờ chờ: thử lại hoặc bỏ cuộc.
            }
        }

        return null;
    }

    public ValueTask DisposeAsync() => _stream.DisposeAsync();
}
