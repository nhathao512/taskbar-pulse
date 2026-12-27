using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace TaskbarMonitor.App;

/// <summary>Bảng nhỏ hiện ở góc phải dưới, tự ẩn khi bấm ra ngoài hoặc nhấn Esc.</summary>
public partial class PanelWindow : Window
{
    private const double ScreenMargin = 12;
    private const int CornerPreferenceAttribute = 33; // DWMWA_WINDOW_CORNER_PREFERENCE
    private const int RoundCorners = 2;

    private readonly MonitorViewModel _monitor;
    private readonly Action _showSettings;
    private long _hiddenAt;

    public PanelWindow(MonitorViewModel monitor, Action showSettings)
    {
        InitializeComponent();
        DataContext = _monitor = monitor;
        _showSettings = showSettings;
        Deactivated += (_, _) => HidePanel();
        SizeChanged += (_, _) => MoveNearTray();
    }

    public void Toggle()
    {
        if (IsVisible)
        {
            HidePanel(); // Widget không lấy focus, nên bảng không tự ẩn khi bấm vào widget.
            return;
        }

        // Bấm icon khi bảng đang mở: bảng mất focus và đã tự ẩn ngay trước đó, nên đừng mở lại.
        if (Environment.TickCount64 - _hiddenAt > 300)
        {
            ShowNearTray();
        }
    }

    public void ShowNearTray()
    {
        _monitor.RefreshIfStale();
        MoveNearTray();
        Show();
        MoveNearTray();
        Activate();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var value = RoundCorners;
        // Nhờ Windows bo góc cửa sổ. Hàm trả mã lỗi trên bản Windows không hỗ trợ, bỏ qua được.
        _ = DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, CornerPreferenceAttribute, ref value, sizeof(int));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            HidePanel();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Alt+F4 chỉ ẩn bảng; app chỉ thoát từ menu của icon khay.
        e.Cancel = true;
        HidePanel();
    }

    private void MoveNearTray()
    {
        var area = SystemParameters.WorkArea; // Vùng màn hình chính, đã trừ taskbar.
        Left = area.Right - Width - ScreenMargin;
        Top = area.Bottom - ActualHeight - ScreenMargin;
    }

    private void HidePanel()
    {
        if (IsVisible)
        {
            _hiddenAt = Environment.TickCount64;
            Hide();
        }
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e) => _showSettings();

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
