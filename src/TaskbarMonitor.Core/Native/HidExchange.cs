namespace TaskbarMonitor.Core.Native;

/// <summary>Gửi một gói và chờ đúng trả lời của nó. Là interface để test giả lập được thiết bị.</summary>
internal interface IHidExchange
{
    /// <returns>null nếu thiết bị không trả lời kịp.</returns>
    Task<byte[]?> SendAsync(byte[] request, Func<byte[], bool> isReply, CancellationToken cancellationToken);
}

/// <summary>Kết nối tới một kênh HID thật. Gói gửi và gói nhận phải cùng kích thước.</summary>
internal sealed class HidExchange(string path, TimeSpan replyTimeout, int maxAttempts) : IHidExchange, IAsyncDisposable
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
                await _stream.WriteAsync(request, timeout.Token);
                while (true)
                {
                    // Thiết bị cũng gửi các gói khác, nên bỏ qua tới khi gặp đúng trả lời.
                    var buffer = new byte[request.Length];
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
