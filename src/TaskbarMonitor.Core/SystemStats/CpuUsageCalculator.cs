namespace TaskbarMonitor.Core.SystemStats;

/// <summary>Tổng thời gian CPU tích lũy từ lúc bật máy. Kernel đã bao gồm cả Idle.</summary>
public readonly record struct CpuTimes(ulong Idle, ulong Kernel, ulong User);

public static class CpuUsageCalculator
{
    /// <summary>% CPU = phần thời gian không rảnh giữa hai lần đo. null nếu không tính được.</summary>
    public static double? Calculate(CpuTimes previous, CpuTimes current)
    {
        if (current.Idle < previous.Idle || current.Kernel < previous.Kernel || current.User < previous.User)
        {
            return null;
        }

        var total = (current.Kernel - previous.Kernel) + (current.User - previous.User);
        if (total == 0)
        {
            return null;
        }

        var idle = current.Idle - previous.Idle;
        return Math.Clamp(100.0 * (1 - ((double)idle / total)), 0, 100);
    }
}
