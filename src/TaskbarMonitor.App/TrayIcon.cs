using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using TaskbarMonitor.Core.Battery;
using Forms = System.Windows.Forms;

namespace TaskbarMonitor.App;

/// <summary>Icon cục pin ở khay hệ thống, mức đầy theo thiết bị yếu pin nhất đang kết nối.</summary>
public sealed partial class TrayIcon : IDisposable
{
    private const int MaxTooltipLength = 127; // Giới hạn của Windows.

    private readonly MonitorViewModel _monitor;
    private readonly Forms.NotifyIcon _icon;
    private (int? Percent, bool IsLow, bool IsLightTaskbar, int Size)? _drawn;

    public TrayIcon(MonitorViewModel monitor, Action togglePanel, Action showSettings, Action exit)
    {
        _monitor = monitor;

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Cài đặt", null, (_, _) => showSettings());
        menu.Items.Add("Thoát", null, (_, _) => exit());

        _icon = new Forms.NotifyIcon { ContextMenuStrip = menu };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                togglePanel();
            }
        };
        _icon.BalloonTipClicked += (_, _) => togglePanel();

        monitor.Updated += Refresh;
        monitor.LowBattery += ShowLowBattery;
        Refresh();
        _icon.Visible = true;
    }

    public void ShowMenu() => _icon.ContextMenuStrip!.Show(Forms.Cursor.Position);

    public void Dispose()
    {
        _monitor.Updated -= Refresh;
        _monitor.LowBattery -= ShowLowBattery;
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Icon?.Dispose();
        _icon.Dispose();
    }

    private void ShowLowBattery(BatteryReading reading) => _icon.ShowBalloonTip(
        5000, $"{reading.Name} sắp hết pin", $"Còn {reading.Percent}%. Hãy sạc sớm.", Forms.ToolTipIcon.Warning);

    private void Refresh()
    {
        var current = _monitor.Devices.Where(d => d.IsCurrent).ToList();

        var lines = current.Select(d => $"{d.Name}: {d.PercentText}{(d.IsCharging ? " ⚡" : "")}")
            .Prepend($"CPU {_monitor.CpuText} · RAM {_monitor.MemoryPercent:F0}%");
        var tooltip = string.Join("\n", lines);
        _icon.Text = tooltip.Length <= MaxTooltipLength ? tooltip : tooltip[..(MaxTooltipLength - 1)] + "…";

        var lowest = current.MinBy(d => d.Percent);
        var state = ((int?)lowest?.Percent, lowest?.IsLow ?? false, IsLightTaskbar(), Forms.SystemInformation.SmallIconSize.Width);
        if (_drawn != state)
        {
            var previous = _icon.Icon;
            _icon.Icon = Draw(state.Item1, state.Item2, state.Item3, state.Item4);
            previous?.Dispose();
            _drawn = state;
        }
    }

    private static Icon Draw(int? percent, bool isLow, bool isLightTaskbar, int size)
    {
        using var bitmap = new Bitmap(size, size);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.ScaleTransform(size / 16f, size / 16f); // Vẽ trên lưới 16x16 rồi phóng theo DPI.

            var color = isLightTaskbar ? Color.FromArgb(32, 32, 32) : Color.White;
            using var outline = new Pen(color, 1.2f);
            using var body = new SolidBrush(color);
            using var fill = new SolidBrush(isLow ? Color.FromArgb(232, 17, 35) : color);

            graphics.DrawRectangle(outline, 1f, 4f, 12f, 8f);
            graphics.FillRectangle(body, 13.6f, 6.3f, 1.6f, 3.4f);
            if (percent is { } value)
            {
                graphics.FillRectangle(fill, 2.6f, 5.6f, Math.Max(1f, 8.8f * value / 100f), 4.8f);
            }
        }

        var handle = bitmap.GetHicon();
        try
        {
            // Clone để Icon tự quản lý bản riêng; handle gốc phải tự giải phóng.
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    private static bool IsLightTaskbar() => Registry.GetValue(
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is 1;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint icon);
}
