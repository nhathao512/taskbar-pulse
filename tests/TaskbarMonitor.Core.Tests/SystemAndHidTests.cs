using TaskbarMonitor.Core.Hid;
using TaskbarMonitor.Core.SystemStats;

namespace TaskbarMonitor.Core.Tests;

public class SystemAndHidTests
{
    [Theory]
    [InlineData(75, 80, 20, 25.0)]
    [InlineData(100, 100, 0, 0.0)]
    [InlineData(0, 60, 40, 100.0)]
    public void Cpu_KernelTimeIncludesIdle(ulong idle, ulong kernel, ulong user, double expected)
    {
        var start = new CpuTimes(1000, 2000, 3000);
        var end = new CpuTimes(1000 + idle, 2000 + kernel, 3000 + user);
        Assert.Equal(expected, CpuUsageCalculator.Calculate(start, end)!.Value, precision: 6);
    }

    [Fact]
    public void Cpu_NoElapsedTimeOrCounterReset_IsNull()
    {
        var times = new CpuTimes(10, 20, 30);
        Assert.Null(CpuUsageCalculator.Calculate(times, times));
        Assert.Null(CpuUsageCalculator.Calculate(times, new CpuTimes(0, 0, 0)));
    }

    [Theory]
    [InlineData(@"HID\VID_373B&PID_133F&MI_01&COL02\8&1&0&0001", "373B:133F")]
    [InlineData(@"HID\vid_258a&pid_010c\8&1", "258A:010C")]
    [InlineData(@"HID\{00001812-0000-1000-8000-00805F9B34FB}_DEV_VID&02046D_PID&B023_REV&0014\9&1", "046D:B023")]
    [InlineData(@"HID\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002046D_PID&B023\9&1", "046D:B023")]
    [InlineData(@"ACPI\PNP0303", null)]
    [InlineData(null, null)]
    public void UsbId_Parses(string? instanceId, string? expected) =>
        Assert.Equal(expected, UsbId.Parse(instanceId)?.ToString());
}
