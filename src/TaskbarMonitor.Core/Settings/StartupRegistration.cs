using Microsoft.Win32;

namespace TaskbarMonitor.Core.Settings;

/// <summary>
/// Bật/tắt tự chạy cùng Windows qua registry của riêng người dùng (HKEY_CURRENT_USER), không cần quyền admin.
/// </summary>
public sealed class StartupRegistration(
    string valueName, string executablePath, string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Run")
{
    private string Command => $"\"{executablePath}\"";

    /// <summary>true chỉ khi registry trỏ đúng file đang chạy; chép app sang chỗ khác thì coi như chưa bật.</summary>
    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(keyPath);
            return string.Equals(key?.GetValue(valueName) as string, Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    public void SetEnabled(bool isEnabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(keyPath);
        if (isEnabled)
        {
            key.SetValue(valueName, Command);
        }
        else
        {
            key.DeleteValue(valueName, throwOnMissingValue: false);
        }
    }
}
