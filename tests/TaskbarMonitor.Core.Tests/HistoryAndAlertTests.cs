using TaskbarMonitor.Core.Battery;

namespace TaskbarMonitor.Core.Tests;

public class HistoryAndAlertTests
{
    private static readonly DateTimeOffset T1 = new(2026, 12, 26, 20, 0, 0, TimeSpan.FromHours(7));
    private static readonly DateTimeOffset T2 = T1.AddMinutes(1);

    private static BatteryReading Current(int percent, string key = "a") =>
        BatteryReading.FromPercent(key, "Mouse", "X", percent, isCurrent: true, isConnected: true);

    [Fact]
    public void History_MissingDevice_ShowsLastPercentAsStale()
    {
        var history = new DeviceHistory([]);
        history.Apply([Current(63)], isComplete: true, T1);

        var reading = Assert.Single(history.Apply([], isComplete: true, T2));

        Assert.Equal((63, BatteryStatus.LastKnown, false, T1),
            (reading.Percent!.Value, reading.Status, reading.IsConnected!.Value, reading.ReadAt!.Value));
    }

    [Fact]
    public void History_ProviderFailed_DoesNotClaimDisconnected()
    {
        var history = new DeviceHistory([new KnownDevice("a", "Mouse", 63, T1)]);
        Assert.Null(Assert.Single(history.Apply([], isComplete: false, T2)).IsConnected);
    }

    [Fact]
    public void History_UnavailableReading_KeepsOldPercentButNeverCurrent()
    {
        var history = new DeviceHistory([new KnownDevice("a", "Mouse", 63, T1)]);
        var asleep = BatteryReading.Unavailable("a", "Mouse", "X", null, "ngủ");

        var reading = Assert.Single(history.Apply([asleep], isComplete: true, T2));

        Assert.Equal((63, BatteryStatus.LastKnown, "ngủ"), (reading.Percent!.Value, reading.Status, reading.Note));
        Assert.Equal(T1, reading.ReadAt);
    }

    [Fact]
    public void History_NeverRead_StaysUnavailable()
    {
        var history = new DeviceHistory([]);
        var unread = BatteryReading.Unavailable("a", "Mouse", "X", null, "?");
        history.Apply([unread], isComplete: true, T1);
        Assert.Null(Assert.Single(history.Apply([], isComplete: true, T2)).Percent);
    }

    [Fact]
    public void History_StoredPercentFromWindows_HasTimeOnlyIfWeReadIt()
    {
        BatteryReading Stored(int percent) => BatteryReading.FromPercent("a", "Mouse", "X", percent, false, false);
        var history = new DeviceHistory([]);
        history.Apply([Current(80)], isComplete: true, T1);

        Assert.Equal(T1, history.Apply([Stored(80)], true, T2)[0].ReadAt);
        Assert.Null(history.Apply([Stored(50)], true, T2)[0].ReadAt);
    }

    [Fact]
    public void Alert_FiresOnceUntilRecharged()
    {
        var detector = new LowBatteryDetector();
        int Alerts(int percent) => detector.Check([Current(percent)], threshold: 20).Count;

        Assert.Equal(0, Alerts(20));
        Assert.Equal(1, Alerts(19));
        Assert.Equal(0, Alerts(15));
        Assert.Equal(0, Alerts(21)); // Dao động quanh ngưỡng.
        Assert.Equal(0, Alerts(19));
        Assert.Equal(0, Alerts(90)); // Đã sạc.
        Assert.Equal(1, Alerts(18));
    }

    [Fact]
    public void Alert_FollowsThresholdChanges()
    {
        var detector = new LowBatteryDetector();
        int Alerts(int threshold) => detector.Check([Current(60)], threshold).Count;

        Assert.Equal(0, Alerts(20));
        Assert.Equal(1, Alerts(65)); // Nâng ngưỡng lên trên mức pin hiện tại.
        Assert.Equal(0, Alerts(70));
        Assert.Equal(0, Alerts(20));
        Assert.Equal(1, Alerts(65));
    }

    [Fact]
    public void Alert_WaitsWhileCharging()
    {
        var detector = new LowBatteryDetector();
        Assert.Empty(detector.Check([Current(10) with { IsCharging = true }], 20));
        Assert.Single(detector.Check([Current(10)], 20));
    }

    [Fact]
    public void History_DisconnectedDevice_IsNotShownAsCharging()
    {
        var history = new DeviceHistory([]);
        Assert.True(history.Apply([Current(63) with { IsCharging = true }], isComplete: true, T1)[0].IsCharging);
        Assert.False(history.Apply([], isComplete: true, T2)[0].IsCharging);
    }

    [Fact]
    public void Alert_TracksDevicesSeparately_AndIgnoresStale()
    {
        var detector = new LowBatteryDetector();
        var stale = BatteryReading.FromPercent("c", "Old", "X", 5, isCurrent: false, isConnected: false);
        Assert.Equal(2, detector.Check([Current(10, "a"), Current(10, "b"), stale], 20).Count);
    }
}
