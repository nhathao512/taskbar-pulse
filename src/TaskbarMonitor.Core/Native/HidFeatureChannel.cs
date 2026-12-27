using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace TaskbarMonitor.Core.Native;

/// <summary>
/// Trao đổi bằng feature report: gói tin mà máy tính chủ động gửi và chủ động lấy về.
/// Mở với quyền 0 vì Windows không cho app mở kênh chuột để đọc/ghi, nhưng vẫn cho dùng feature report.
/// </summary>
internal sealed partial class HidFeatureChannel : IDisposable
{
    private readonly SafeFileHandle _handle;

    private HidFeatureChannel(SafeFileHandle handle) => _handle = handle;

    public static HidFeatureChannel? Open(string path)
    {
        var handle = HidChannel.OpenForInfo(path);
        if (!handle.IsInvalid)
        {
            return new HidFeatureChannel(handle);
        }

        handle.Dispose();
        return null;
    }

    public bool Send(byte[] report) => HidD_SetFeature(_handle, report, report.Length);

    /// <param name="reportId">Số hiệu gói muốn lấy, nằm ở byte đầu. 0 nếu kênh chỉ có một loại gói.</param>
    public byte[]? Receive(int length, byte reportId = 0)
    {
        var report = new byte[length];
        report[0] = reportId;
        return HidD_GetFeature(_handle, report, length) ? report : null;
    }

    public void Dispose() => _handle.Dispose();

    [LibraryImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool HidD_SetFeature(SafeFileHandle handle, [In] byte[] report, int length);

    [LibraryImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool HidD_GetFeature(SafeFileHandle handle, [In, Out] byte[] report, int length);
}

/// <summary>Gửi lệnh bằng feature report rồi hỏi lại nhiều lần tới khi có trả lời.</summary>
internal sealed class HidFeatureExchange(
    HidFeatureChannel channel, int length, int attempts, int polls, TimeSpan pollInterval) : IHidExchange
{
    public async Task<byte[]?> SendAsync(byte[] request, Func<byte[], bool> isReply, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            if (!channel.Send(HidFrame.Pad(request, length)))
            {
                return null;
            }

            for (var poll = 0; poll < polls; poll++)
            {
                await Task.Delay(pollInterval, cancellationToken);
                if (channel.Receive(length, request[0]) is { } reply && isReply(reply))
                {
                    return reply;
                }
            }
        }

        return null;
    }
}
