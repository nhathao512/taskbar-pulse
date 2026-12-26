using System.Runtime.InteropServices;
using TaskbarMonitor.Core.Taskbar;

namespace TaskbarMonitor.App.Taskbar;

/// <summary>Các hàm Win32 để tìm taskbar và điều khiển thứ tự cửa sổ.</summary>
internal static partial class TaskbarNative
{
    private const int ExtendedStyle = -20;
    private const long NoActivate = 0x08000000;  // Bấm vào không cướp focus của app đang dùng.
    private const long ToolWindow = 0x00000080;  // Không hiện trong Alt+Tab.
    private const uint KeepSize = 0x0001;
    private const uint KeepPosition = 0x0002;
    private const uint DoNotActivate = 0x0010;
    private const uint PreviousWindow = 3;       // Cửa sổ nằm ngay phía trên.
    private const uint RootWindow = 2;
    private const uint PrimaryMonitor = 1;
    private const uint SkipOwnProcess = 0x0002;
    private static readonly nint Topmost = -1;

    public const uint ForegroundChanged = 0x0003;
    public const uint LocationChanged = 0x800B;

    public delegate void WinEventHandler(
        nint hook, uint eventType, nint window, int objectId, int childId, uint thread, uint time);

    public static nint FindTaskbar() => FindWindowW("Shell_TrayWnd", null);

    public static PixelRect GetRect(nint window) =>
        GetWindowRect(window, out var rect) ? rect.ToPixelRect() : default;

    public static int? GetTrayLeft(nint taskbar)
    {
        var tray = FindWindowExW(taskbar, 0, "TrayNotifyWnd", null);
        return tray != 0 && GetWindowRect(tray, out var rect) && rect.Right > rect.Left ? rect.Left : null;
    }

    public static PixelRect GetScreen(nint window)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfoW(MonitorFromWindow(window, PrimaryMonitor), ref info) ? info.Bounds.ToPixelRect() : default;
    }

    public static double GetScale(nint window) => GetDpiForWindow(window) / 96.0;

    /// <summary>
    /// true nếu có cửa sổ khác che cả hai đầu taskbar, tức là đang có app toàn màn hình.
    /// Dùng hai điểm vì menu hoặc tooltip có thể che tạm một đầu.
    /// </summary>
    public static bool IsCovered(nint taskbar, PixelRect bar, int trayLeft)
    {
        var y = bar.Top + (bar.Height / 2);
        return !IsTaskbarAt(bar.Left + 4) && !IsTaskbarAt((trayLeft + bar.Right) / 2);

        bool IsTaskbarAt(int x) => GetAncestor(WindowFromPoint(new Point { X = x, Y = y }), RootWindow) == taskbar;
    }

    public static void MakeOverlay(nint window) => SetWindowLongPtrW(
        window, ExtendedStyle, (nint)(GetWindowLongPtrW(window, ExtendedStyle) | NoActivate | ToolWindow));

    public static void Move(nint window, int left, int top) =>
        SetWindowPos(window, Topmost, left, top, 0, 0, KeepSize | DoNotActivate);

    /// <summary>Taskbar tự nhảy lên trên khi được bấm vào; khi đó đưa widget lên lại.</summary>
    public static void KeepAbove(nint window, nint taskbar)
    {
        for (var above = GetWindow(window, PreviousWindow); above != 0; above = GetWindow(above, PreviousWindow))
        {
            if (above == taskbar)
            {
                SetWindowPos(window, Topmost, 0, 0, 0, 0, KeepSize | KeepPosition | DoNotActivate);
                return;
            }
        }
    }

    /// <summary>Đăng ký nghe sự kiện cửa sổ. Handler phải được giữ tham chiếu để không bị dọn rác.</summary>
    public static nint Listen(uint eventType, WinEventHandler handler, nint onlyWindow = 0)
    {
        uint process = 0;
        var thread = onlyWindow == 0 ? 0 : GetWindowThreadProcessId(onlyWindow, out process);
        return SetWinEventHook(
            eventType, eventType, 0, Marshal.GetFunctionPointerForDelegate(handler), process, thread, SkipOwnProcess);
    }

    public static void StopListening(nint hook)
    {
        if (hook != 0)
        {
            UnhookWinEvent(hook);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly PixelRect ToPixelRect() => new(Left, Top, Right, Bottom);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Bounds;
        public NativeRect WorkArea;
        public uint Flags;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowW(string className, string? title);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowExW(nint parent, nint after, string className, string? title);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out NativeRect rect);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromWindow(nint window, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint WindowFromPoint(Point point);

    [LibraryImport("user32.dll")]
    private static partial nint GetAncestor(nint window, uint flags);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindow(nint window, uint command);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindowLongPtrW(nint window, int index);

    [LibraryImport("user32.dll")]
    private static partial nint SetWindowLongPtrW(nint window, int index, nint value);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint process);

    [LibraryImport("user32.dll")]
    private static partial nint SetWinEventHook(
        uint first, uint last, nint module, nint handler, uint process, uint thread, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWinEvent(nint hook);
}
