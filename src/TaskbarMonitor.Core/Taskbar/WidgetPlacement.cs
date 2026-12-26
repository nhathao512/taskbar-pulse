namespace TaskbarMonitor.Core.Taskbar;

/// <summary>Hình chữ nhật theo pixel thật của màn hình.</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
}

/// <param name="TrayLeft">Mép trái của khay hệ thống.</param>
/// <param name="ButtonsRight">Mép phải của nút cuối cùng trên taskbar; null nếu không nhận ra bố cục.</param>
public sealed record TaskbarLayout(PixelRect Taskbar, PixelRect Screen, int? TrayLeft, int? ButtonsRight);

public enum PlacementStatus
{
    Placed,
    /// <summary>Taskbar tự ẩn, đang trượt ra ngoài màn hình.</summary>
    TaskbarHidden,
    UnknownLayout,
    NotEnoughRoom,
}

public readonly record struct WidgetPlacement(PlacementStatus Status, int Left = 0, int Top = 0)
{
    /// <summary>Đặt widget sát bên trái khay. Không chắc bố cục thì không đặt, thay vì đè lên thứ khác.</summary>
    public static WidgetPlacement Calculate(TaskbarLayout layout, int widgetWidth, int gap)
    {
        var bar = layout.Taskbar;

        // Taskbar dọc, hoặc khay không nằm bên trong taskbar.
        if (bar.Height <= 0 || bar.Width <= bar.Height
            || layout.TrayLeft is not { } trayLeft || trayLeft <= bar.Left || trayLeft >= bar.Right)
        {
            return new WidgetPlacement(PlacementStatus.UnknownLayout);
        }

        var visibleHeight = Math.Min(bar.Bottom, layout.Screen.Bottom) - Math.Max(bar.Top, layout.Screen.Top);
        if (visibleHeight < bar.Height * 0.9)
        {
            return new WidgetPlacement(PlacementStatus.TaskbarHidden);
        }

        if (layout.ButtonsRight is not { } buttonsRight)
        {
            return new WidgetPlacement(PlacementStatus.UnknownLayout);
        }

        var left = trayLeft - gap - widgetWidth;
        return left < buttonsRight + gap
            ? new WidgetPlacement(PlacementStatus.NotEnoughRoom)
            : new WidgetPlacement(PlacementStatus.Placed, left, bar.Top);
    }
}
