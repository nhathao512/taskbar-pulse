using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using TaskbarMonitor.App.Taskbar;
using TaskbarMonitor.Core.Settings;

namespace TaskbarMonitor.App;

public partial class App : Application
{
    // Đặt biến môi trường này để chạy bản thử nghiệm song song với bản đang dùng, với dữ liệu riêng.
    private static readonly string AppId = "TaskbarMonitor" + Environment.GetEnvironmentVariable("TASKBARMONITOR_PROFILE");
    private static readonly string InstanceName = $@"Local\{AppId}.SingleInstance";

    // Mutex và EventWaitHandle là đối tượng của Windows, dùng chung được giữa các tiến trình.
    private Mutex? _instanceMutex;
    private EventWaitHandle? _showSignal;
    private RegisteredWaitHandle? _showSignalWait;
    private TrayIcon? _trayIcon;
    private TaskbarWidget? _widget;
    private MonitorViewModel? _monitor;
    private PanelWindow? _panel;
    private SettingsWindow? _settingsWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Cửa sổ nhỏ, ít chuyển động: vẽ bằng CPU để khỏi nạp driver đồ họa, tiết kiệm RAM.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName + ".Show");
        _instanceMutex = new Mutex(initiallyOwned: true, InstanceName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            // App đã chạy: nhờ bản đang chạy mở bảng, rồi thoát.
            _showSignal.Set();
            Shutdown();
            return;
        }

        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppId);
        _monitor = new MonitorViewModel(folder);
        _panel = new PanelWindow(_monitor, ShowSettings);
        _trayIcon = new TrayIcon(_monitor, _panel.Toggle, ShowSettings, Shutdown);
        _widget = new TaskbarWidget(_monitor, _panel.Toggle, _trayIcon.ShowMenu);
        _showSignalWait = ThreadPool.RegisterWaitForSingleObject(
            _showSignal, (_, _) => Dispatcher.BeginInvoke(_panel.ShowNearTray), null, Timeout.Infinite, executeOnlyOnce: false);

        _monitor.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showSignalWait?.Unregister(null);
        _widget?.Dispose();
        _monitor?.Dispose();
        _trayIcon?.Dispose(); // Không dọn thì icon "ma" còn lại trong khay.
        _showSignal?.Dispose();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    private void ShowSettings()
    {
        if (_settingsWindow is null)
        {
            var startup = new StartupRegistration(AppId, Environment.ProcessPath!);
            _settingsWindow = new SettingsWindow { DataContext = new SettingsViewModel(_monitor!, startup, _widget!) };
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }

        _settingsWindow.Activate();
    }
}
