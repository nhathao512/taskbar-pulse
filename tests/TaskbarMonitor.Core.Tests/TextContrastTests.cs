using TaskbarMonitor.Core.Taskbar;

namespace TaskbarMonitor.Core.Tests;

public class TextContrastTests
{
    private static int[] Fill(int color) => Enumerable.Repeat(color, 1000).ToArray();

    [Theory]
    [InlineData(0x202020, false)]
    [InlineData(0xF3F3F3, true)]
    [InlineData(0x0000FF, false)] // Xanh dương: mắt thấy tối.
    [InlineData(0x00FF00, true)]  // Xanh lá: mắt thấy sáng.
    public void PicksReadableColor(int background, bool useDark) =>
        Assert.Equal(useDark, TextContrast.ShouldUseDarkText(Fill(background), null));

    [Fact]
    public void IgnoresTheTextItself()
    {
        // Nền tối, chữ đang trắng chiếm 30% điểm ảnh.
        var pixels = Fill(0x101010);
        Array.Fill(pixels, 0xFFFFFF, 0, 300);
        Assert.False(TextContrast.ShouldUseDarkText(pixels, current: false));
    }

    [Fact]
    public void DoesNotFlickerOnMiddleBrightness()
    {
        foreach (var color in new[] { 0x757575, 0x808080, 0x8B8B8B })
        {
            Assert.True(TextContrast.ShouldUseDarkText(Fill(color), current: true));
            Assert.False(TextContrast.ShouldUseDarkText(Fill(color), current: false));
        }
    }

    [Fact]
    public void CaptureFailed_KeepsCurrentColor()
    {
        Assert.True(TextContrast.ShouldUseDarkText([], current: true));
        Assert.False(TextContrast.ShouldUseDarkText([], current: null));
    }
}
