using TaskbarMonitor.Core.Taskbar;

namespace TaskbarMonitor.Core.Tests;

public class WidgetPlacementTests
{
    private static readonly PixelRect Screen = new(0, 0, 2560, 1440);
    private static readonly PixelRect Bar = new(0, 1392, 2560, 1440);

    private static WidgetPlacement Place(PixelRect? bar = null, int? trayLeft = 2320, int? buttonsRight = 495, int width = 300) =>
        WidgetPlacement.Calculate(new TaskbarLayout(bar ?? Bar, Screen, trayLeft, buttonsRight), width, gap: 8);

    [Fact]
    public void PlacesLeftOfTray() => Assert.Equal(new WidgetPlacement(PlacementStatus.Placed, 2012, 1392), Place());

    [Theory]
    [InlineData(2004, PlacementStatus.Placed)]
    [InlineData(2005, PlacementStatus.NotEnoughRoom)]
    public void NeverOverlapsButtons(int buttonsRight, PlacementStatus expected) =>
        Assert.Equal(expected, Place(buttonsRight: buttonsRight).Status);

    [Fact]
    public void UnknownLayouts_AreNotPlaced()
    {
        Assert.Equal(PlacementStatus.UnknownLayout, Place(trayLeft: null).Status);
        Assert.Equal(PlacementStatus.UnknownLayout, Place(buttonsRight: null).Status);
        Assert.Equal(PlacementStatus.UnknownLayout, Place(trayLeft: 0).Status); // Giao diện phải-sang-trái.
        Assert.Equal(PlacementStatus.UnknownLayout, Place(bar: new PixelRect(0, 0, 48, 1440)).Status); // Taskbar dọc.
        Assert.Equal(PlacementStatus.UnknownLayout, Place(bar: default(PixelRect)).Status);
    }

    [Fact]
    public void AutoHiddenTaskbar_IsDetected()
    {
        Assert.Equal(PlacementStatus.TaskbarHidden, Place(bar: new PixelRect(0, 1438, 2560, 1486)).Status);
        Assert.Equal(PlacementStatus.TaskbarHidden, Place(bar: new PixelRect(0, 1410, 2560, 1458)).Status); // Đang trượt.
    }

    [Fact]
    public void TopTaskbar_Works() =>
        Assert.Equal(new WidgetPlacement(PlacementStatus.Placed, 2012, 0), Place(bar: new PixelRect(0, 0, 2560, 48)));
}
