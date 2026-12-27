using System.Windows.Interop;
using System.Windows.Threading;
using TaskbarMonitor.Core.Taskbar;

namespace TaskbarMonitor.App.Taskbar;

/// <summary>
/// Giữ widget nằm đúng chỗ trên taskbar và ẩn nó khi không phù hợp.
/// Khi widget ẩn, icon khay vẫn hoạt động bình thường.
/// </summary>
public sealed class TaskbarWidget : IDisposable
{
    private const double Gap = 8;
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ButtonsInterval = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan ColorInterval = TimeSpan.FromSeconds(3);

    private readonly MonitorViewModel _monitor;
    private readonly WidgetWindow _window;
    private readonly nint _handle;
    private readonly DispatcherTimer _timer;
    private readonly TaskbarNative.WinEventHandler _onWindowEvent;
    private readonly nint _foregroundHook;

    private nint _taskbar;
    private nint _locationHook;
    private PixelRect _barRect;
    private int? _buttonsRight;
    private bool _isReadingButtons;
    private DateTime _buttonsReadAt;
    private bool _isDisposed;
    private bool? _useDarkText;
    private DateTime _colorReadAt;

    public TaskbarWidget(MonitorViewModel monitor, Action togglePanel, Action showMenu)
    {
        _monitor = monitor;
        _window = new WidgetWindow(togglePanel, showMenu) { DataContext = monitor };
        _handle = new WindowInteropHelper(_window).EnsureHandle(); // Tạo cửa sổ nhưng chưa hiện.
        TaskbarNative.MakeOverlay(_handle);
        HwndSource.FromHwnd(_handle)!.AddHook(OnMessage);

        // Giữ delegate trong field: Windows gọi lại nó, nên không được để bị dọn rác.
        _onWindowEvent = OnWindowEvent;
        _foregroundHook = TaskbarNative.Listen(TaskbarNative.ForegroundChanged, _onWindowEvent);

        _timer = new DispatcherTimer(CheckInterval, DispatcherPriority.Background, (_, _) => Update(), _window.Dispatcher);
        monitor.Updated += Update;
        Update();
    }

    /// <summary>Giải thích cho người dùng vì sao widget đang hiện hoặc ẩn.</summary>
    public string Status { get; private set; } = "";

    public void Dispose()
    {
        _isDisposed = true;
        _timer.Stop();
        _monitor.Updated -= Update;
        TaskbarNative.StopListening(_foregroundHook);
        TaskbarNative.StopListening(_locationHook);
        _window.Close();
    }

    /// <summary>Windows gửi WM_DEVICECHANGE tới mọi cửa sổ khi có thiết bị vừa cắm hoặc rút.</summary>
    private nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        const int deviceChange = 0x0219;
        const int deviceListChanged = 0x0007;
        if (message == deviceChange && wParam == deviceListChanged)
        {
            _monitor.OnDevicesChanged();
        }

        return 0;
    }

    private void OnWindowEvent(nint hook, uint eventType, nint window, int objectId, int childId, uint thread, uint time)
    {
        // Taskbar phát sự kiện vị trí rất dày; chỉ xử lý khi khung của nó thật sự đổi (đang trượt ẩn/hiện).
        if (eventType == TaskbarNative.ForegroundChanged
            || (window == _taskbar && objectId == 0 && TaskbarNative.GetRect(_taskbar) != _barRect))
        {
            Update();
        }
    }

    public void Update()
    {
        if (_isDisposed)
        {
            return;
        }

        if (!_monitor.Settings.ShowOnTaskbar)
        {
            Hide("Đang tắt.");
            return;
        }

        TrackTaskbar();
        if (_taskbar == 0)
        {
            Hide("Không tìm thấy taskbar.");
            return;
        }

        var bar = _barRect = TaskbarNative.GetRect(_taskbar);
        var trayLeft = TaskbarNative.GetTrayLeft(_taskbar);
        var scale = TaskbarNative.GetScale(_taskbar);

        if (trayLeft is { } tray)
        {
            if (TaskbarNative.IsCovered(_taskbar, bar, tray))
            {
                Hide("Taskbar đang ẩn hoặc bị app toàn màn hình che.");
                return;
            }

            _ = ReadButtonsAsync(_taskbar, tray);
        }

        _window.Prepare(bar.Height / scale);
        var width = (int)Math.Ceiling(_window.Width * scale);
        var layout = new TaskbarLayout(bar, TaskbarNative.GetScreen(_taskbar), trayLeft, _buttonsRight);
        var placement = WidgetPlacement.Calculate(layout, width, (int)Math.Round(Gap * scale));

        switch (placement.Status)
        {
            case PlacementStatus.Placed:
                UpdateTextColor(new PixelRect(placement.Left, placement.Top, placement.Left + width, placement.Top + bar.Height));
                Show(placement);
                break;
            case PlacementStatus.NotEnoughRoom:
                Hide("Taskbar không đủ chỗ, đang dùng icon ở khay.");
                break;
            case PlacementStatus.TaskbarHidden:
                Hide("Taskbar đang tự ẩn.");
                break;
            default:
                Hide("Không nhận ra bố cục taskbar, đang dùng icon ở khay.");
                break;
        }
    }

    private void Show(WidgetPlacement placement)
    {
        var current = TaskbarNative.GetRect(_handle);
        if (current.Left != placement.Left || current.Top != placement.Top)
        {
            TaskbarNative.Move(_handle, placement.Left, placement.Top);
        }

        if (!_window.IsVisible)
        {
            _window.Show();
            TaskbarNative.Move(_handle, placement.Left, placement.Top);
        }

        TaskbarNative.KeepAbove(_handle, _taskbar);
        Status = "Đang hiện trên taskbar.";
    }

    private void Hide(string reason)
    {
        Status = reason;
        if (_window.IsVisible)
        {
            _window.Hide();
        }
    }

    /// <summary>
    /// Không dựa vào theme sáng/tối: taskbar trong suốt để lộ hình nền, nên phải nhìn màu thật phía sau chữ.
    /// </summary>
    private void UpdateTextColor(PixelRect area)
    {
        if (DateTime.UtcNow - _colorReadAt < ColorInterval)
        {
            return;
        }

        _colorReadAt = DateTime.UtcNow;
        var useDarkText = TextContrast.ShouldUseDarkText(ScreenSampler.Capture(area), _useDarkText);
        if (_useDarkText != useDarkText)
        {
            _useDarkText = useDarkText;
            _window.SetTextColor(useDarkText);
        }
    }

    /// <summary>Explorer khởi động lại sẽ tạo taskbar mới, nên phải tìm lại và nghe lại từ đầu.</summary>
    private void TrackTaskbar()
    {
        var taskbar = TaskbarNative.FindTaskbar();
        if (taskbar == _taskbar)
        {
            return;
        }

        TaskbarNative.StopListening(_locationHook);
        _taskbar = taskbar;
        _buttonsRight = null;
        _buttonsReadAt = default;
        _locationHook = taskbar == 0 ? 0
            : TaskbarNative.Listen(TaskbarNative.LocationChanged, _onWindowEvent, taskbar);
    }

    private async Task ReadButtonsAsync(nint taskbar, int trayLeft)
    {
        if (_isReadingButtons || DateTime.UtcNow - _buttonsReadAt < ButtonsInterval)
        {
            return;
        }

        _isReadingButtons = true;
        try
        {
            var right = await Task.Run(() => TaskbarButtons.FindRightEdge(taskbar, trayLeft));
            if (taskbar == _taskbar)
            {
                _buttonsReadAt = DateTime.UtcNow;
                if (_buttonsRight != right)
                {
                    _buttonsRight = right;
                    Update();
                }
            }
        }
        finally
        {
            _isReadingButtons = false;
        }
    }
}
