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

    public byte[]? Receive(int length)
    {
        var report = new byte[length]; // Byte đầu là report ID, ở đây luôn bằng 0.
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
