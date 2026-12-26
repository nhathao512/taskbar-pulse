using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace TaskbarMonitor.App.Taskbar;

public partial class WidgetWindow : Window
{
    private static readonly Brush Idle = new SolidColorBrush(Color.FromArgb(1, 128, 128, 128));
    private static readonly Brush Hover = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128));

    private readonly Action _togglePanel;
    private readonly Action _showMenu;

    public WidgetWindow(Action togglePanel, Action showMenu)
    {
        InitializeComponent();
        _togglePanel = togglePanel;
        _showMenu = showMenu;
    }

    /// <summary>
    /// Khớp chiều cao và màu chữ với taskbar, rồi chỉnh bề rộng vừa nội dung.
    /// Tự đo thay vì dùng SizeToContent, vì cửa sổ chưa hiện lần nào thì SizeToContent chưa có tác dụng.
    /// </summary>
    public void Prepare(double height, bool isLightTaskbar)
    {
        Height = height;
        Foreground = isLightTaskbar ? Brushes.Black : Brushes.White;
        Surface.Measure(new Size(double.PositiveInfinity, height));
        Width = Math.Ceiling(Surface.DesiredSize.Width);
    }

    protected override void OnMouseEnter(MouseEventArgs e) => Surface.Background = Hover;

    protected override void OnMouseLeave(MouseEventArgs e) => Surface.Background = Idle;

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => _togglePanel();

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) => _showMenu();
}
