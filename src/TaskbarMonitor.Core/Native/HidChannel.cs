using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace TaskbarMonitor.Core.Native;

internal sealed record HidCapabilities(ushort UsagePage, ushort Usage, ushort InputLength, ushort OutputLength);

/// <summary>
/// Mở một kênh HID để đọc/ghi gói tin ("report").
/// Usage page cho biết kênh dùng làm gì; từ 0xFF00 trở lên là kênh riêng của hãng.
/// </summary>
internal static partial class HidChannel
{
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint ShareReadWrite = 0x3; // Cho phép app của hãng dùng cùng lúc.
    private const uint OpenExisting = 3;
    private const uint Overlapped = 0x40000000; // Cần cho đọc/ghi bất đồng bộ (async).
    private const int HidpStatusSuccess = 0x00110000;

    private const int MaxAttempts = 2;
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(1);

    /// <summary>Đọc mô tả kênh mà driver Windows đã lưu, không gửi gì tới thiết bị.</summary>
    public static unsafe HidCapabilities? GetCapabilities(string path)
    {
        // Quyền truy cập = 0: chỉ hỏi thông tin, không đọc/ghi được.
        using var handle = CreateFileW(path, 0, ShareReadWrite, 0, OpenExisting, 0, 0);
        if (handle.IsInvalid || !HidD_GetPreparsedData(handle, out var preparsed))
        {
            return null;
        }

        try
        {
            // HIDP_CAPS gồm 32 số ushort; ta chỉ cần các số đầu tiên.
            var caps = stackalloc ushort[32];
            return HidP_GetCaps(preparsed, caps) == HidpStatusSuccess
                ? new HidCapabilities(UsagePage: caps[1], Usage: caps[0], InputLength: caps[2], OutputLength: caps[3])
                : null;
        }
        finally
        {
            HidD_FreePreparsedData(preparsed);
        }
    }

    /// <summary>Tìm kênh khớp chính xác mọi thông số. Đây là chốt an toàn trước khi gửi lệnh.</summary>
    public static string? Find(IEnumerable<string> paths, HidCapabilities expected) =>
        paths.FirstOrDefault(path => GetCapabilities(path) == expected);

    /// <summary>Gửi lệnh rồi đọc tới khi parse nhận ra đúng trả lời. null nếu thiết bị không trả lời.</summary>
    public static async Task<T?> QueryAsync<T>(
        string path, byte[] request, Func<byte[], T?> parse, CancellationToken cancellationToken) where T : struct
    {
        await using var stream = Open(path);

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ReplyTimeout);
            try
            {
                await stream.WriteAsync(request, timeout.Token);
                while (true)
                {
                    // Thiết bị cũng gửi các gói khác, nên bỏ qua tới khi gặp đúng trả lời.
                    var buffer = new byte[request.Length];
                    var length = await stream.ReadAsync(buffer, timeout.Token);
                    if (parse(buffer[..length]) is { } result)
                    {
                        return result;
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

    private static FileStream Open(string path)
    {
        var handle = CreateFileW(path, GenericRead | GenericWrite, ShareReadWrite, 0, OpenExisting, Overlapped, 0);
        if (handle.IsInvalid)
        {
            var message = new Win32Exception().Message;
            handle.Dispose();
            throw new IOException(message);
        }

        // bufferSize 0: mỗi lần đọc/ghi phải là đúng một gói tin.
        return new FileStream(handle, FileAccess.ReadWrite, bufferSize: 0, isAsync: true);
    }

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(
        string path, uint access, uint share, nint security, uint creation, uint flags, nint template);

    [LibraryImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool HidD_GetPreparsedData(SafeFileHandle handle, out nint preparsed);

    [LibraryImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool HidD_FreePreparsedData(nint preparsed);

    [LibraryImport("hid.dll")]
    private static unsafe partial int HidP_GetCaps(nint preparsed, ushort* capabilities);
}
