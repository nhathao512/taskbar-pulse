namespace TaskbarMonitor.Core.Taskbar;

/// <summary>Chọn chữ đen hay trắng theo màu thật đang nằm sau chữ, vì taskbar có thể trong suốt.</summary>
public static class TextContrast
{
    private const int Middle = 128;
    private const int Margin = 16; // Chỉ đổi màu khi nền lệch hẳn, để chữ không nhấp nháy đen trắng.

    /// <param name="pixels">Điểm ảnh dạng 0xAARRGGBB, chụp cả vùng widget.</param>
    /// <param name="current">Đang dùng chữ đen hay không; null nếu chưa chọn lần nào.</param>
    public static bool ShouldUseDarkText(ReadOnlySpan<int> pixels, bool? current)
    {
        if (pixels.IsEmpty)
        {
            return current ?? false;
        }

        // Dùng trung vị thay vì trung bình: chữ chỉ chiếm phần nhỏ nên không ảnh hưởng tới kết quả.
        Span<int> histogram = stackalloc int[256];
        foreach (var pixel in pixels)
        {
            histogram[GetBrightness(pixel)]++;
        }

        var median = 0;
        for (var seen = histogram[0]; seen * 2 < pixels.Length; seen += histogram[median])
        {
            median++;
        }

        return current switch
        {
            true => median >= Middle - Margin,
            false => median > Middle + Margin,
            null => median >= Middle,
        };
    }

    /// <summary>Độ sáng theo cảm nhận của mắt: xanh lá sáng nhất, xanh dương tối nhất.</summary>
    private static int GetBrightness(int pixel)
    {
        var (red, green, blue) = ((pixel >> 16) & 0xFF, (pixel >> 8) & 0xFF, pixel & 0xFF);
        return ((red * 299) + (green * 587) + (blue * 114)) / 1000;
    }
}
