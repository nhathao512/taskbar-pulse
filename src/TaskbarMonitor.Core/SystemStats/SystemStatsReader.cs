using System.ComponentModel;
using System.Runtime.InteropServices;

namespace TaskbarMonitor.Core.SystemStats;

/// <param name="CpuPercent">null ở lần đọc đầu, vì cần hai lần đo mới tính được.</param>
public sealed record SystemStatsSample(double? CpuPercent, double MemoryPercent, ulong UsedMemoryBytes, ulong TotalMemoryBytes);

/// <summary>Đọc CPU và RAM toàn máy. Mỗi lần gọi Read() tính CPU so với lần trước.</summary>
public sealed partial class SystemStatsReader
{
    private CpuTimes? _previous;

    public SystemStatsSample Read()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
        {
            throw new Win32Exception(); // Tự lấy mã lỗi Win32 gần nhất.
        }

        var current = new CpuTimes(idle, kernel, user);
        var cpu = _previous is { } previous ? CpuUsageCalculator.Calculate(previous, current) : null;
        _previous = current;

        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref memory))
        {
            throw new Win32Exception();
        }

        var used = memory.TotalPhysical - memory.AvailablePhysical;
        return new SystemStatsSample(cpu, 100.0 * used / memory.TotalPhysical, used, memory.TotalPhysical);
    }

    // Thứ tự và kiểu các field phải khớp đúng cấu trúc MEMORYSTATUSEX của Windows.
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    // FILETIME là hai số 32-bit liền nhau, thấp trước, nên đọc được như một ulong.
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
