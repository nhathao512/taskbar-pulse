using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using TaskbarMonitor.Core.Taskbar;

namespace TaskbarMonitor.App.Taskbar;

/// <summary>Đọc màu một vùng nhỏ trên màn hình. Ảnh chỉ nằm trong RAM và bị bỏ ngay sau khi tính màu.</summary>
internal static class ScreenSampler
{
    /// <summary>Trả về mảng rỗng khi không chụp được, ví dụ lúc màn hình đang khóa.</summary>
    public static int[] Capture(PixelRect area)
    {
        try
        {
            using var bitmap = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.CopyFromScreen(area.Left, area.Top, 0, 0, bitmap.Size);
            }

            var data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly, bitmap.PixelFormat);
            try
            {
                var pixels = new int[area.Width * area.Height];
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                return pixels;
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }
        catch (Exception ex) when (ex is Win32Exception or ArgumentException or ExternalException)
        {
            return [];
        }
    }
}
