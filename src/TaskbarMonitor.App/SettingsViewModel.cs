using TaskbarMonitor.App.Taskbar;
using TaskbarMonitor.Core.Settings;

namespace TaskbarMonitor.App;

/// <summary>Mọi thay đổi có hiệu lực và được lưu ngay, không cần nút Lưu.</summary>
public sealed class SettingsViewModel(MonitorViewModel monitor, StartupRegistration startup, TaskbarWidget widget) : ObservableObject
{
    public int MinThreshold => AppSettings.MinThreshold;
    public int MaxThreshold => AppSettings.MaxThreshold;

    public bool StartWithWindows
    {
        get => startup.IsEnabled;
        set
        {
            startup.SetEnabled(value);
            OnPropertyChanged();
        }
    }

    public bool ShowOnTaskbar
    {
        get => monitor.Settings.ShowOnTaskbar;
        set
        {
            monitor.Settings = monitor.Settings with { ShowOnTaskbar = value };
            widget.Update();
            OnPropertyChanged();
            OnPropertyChanged(nameof(TaskbarStatus));
        }
    }

    public string TaskbarStatus => widget.Status;

    public int LowBatteryThreshold
    {
        get => monitor.Settings.LowBatteryThreshold;
        set
        {
            if (value != monitor.Settings.LowBatteryThreshold)
            {
                monitor.Settings = monitor.Settings with { LowBatteryThreshold = value };
                OnPropertyChanged();
            }
        }
    }

    public IReadOnlyList<DeviceChoice> Devices { get; } =
        monitor.KnownDevices.Select(d => new DeviceChoice(monitor, d.Key, d.Name)).ToList();
}

public sealed class DeviceChoice(MonitorViewModel monitor, string key, string name) : ObservableObject
{
    public string Name => name;

    public bool IsVisible
    {
        get => !monitor.Settings.HiddenDeviceKeys.Contains(key);
        set
        {
            var hidden = monitor.Settings.HiddenDeviceKeys.Where(k => k != key);
            monitor.Settings = monitor.Settings with { HiddenDeviceKeys = [.. value ? hidden : hidden.Append(key)] };
            OnPropertyChanged();
        }
    }
}
