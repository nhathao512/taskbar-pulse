using TaskbarMonitor.Core.Battery;

namespace TaskbarMonitor.Core.Tests;

public class BatteryTests
{
    private static BatteryReading Read(int percent, bool isCurrent, bool? connected = true, string source = "A") =>
        BatteryReading.FromPercent("bt:1", "Device", source, percent, isCurrent, connected);

    private static BatteryReading Fail(string reason, bool? connected = null, string source = "B") =>
        BatteryReading.Unavailable("bt:1", "Device", source, connected, reason);

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    [InlineData(255)]
    public void OutOfRangePercent_BecomesUnavailable(int percent)
    {
        var reading = Read(percent, isCurrent: true);
        Assert.Equal(BatteryStatus.Unavailable, reading.Status);
        Assert.Null(reading.Percent);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void BoundaryPercent_IsValid(int percent) => Assert.Equal(percent, Read(percent, isCurrent: true).Percent);

    [Fact]
    public void Merge_PrefersCurrentOverLastKnownAndUnavailable()
    {
        var merged = Assert.Single(BatteryReadingMerger.Merge([Fail("x"), Read(80, false), Read(50, true)]));
        Assert.Equal(50, merged.Percent);
        Assert.Equal(BatteryStatus.Current, merged.Status);
    }

    [Fact]
    public void Merge_KeepsLastKnownAsStale()
    {
        var merged = Assert.Single(BatteryReadingMerger.Merge([Fail("x", false), Read(80, false, false)]));
        Assert.Equal(BatteryStatus.LastKnown, merged.Status);
        Assert.False(merged.IsConnected);
    }

    [Fact]
    public void Merge_AllUnavailable_CombinesReasons()
    {
        var merged = Assert.Single(BatteryReadingMerger.Merge([Fail("x", source: "A"), Fail("y", source: "B")]));
        Assert.Null(merged.Percent);
        Assert.Equal("x; y", merged.Note);
        Assert.Equal("A + B", merged.Source);
        Assert.Null(merged.IsConnected);
    }

    [Fact]
    public async Task Service_OneProviderFails_OthersStillReturn()
    {
        var service = new BatteryService([new FakeProvider(() => throw new InvalidOperationException("boom")),
            new FakeProvider(() => [Read(70, true)])]);

        var snapshot = await service.ReadAllAsync(CancellationToken.None);

        Assert.Equal(70, Assert.Single(snapshot.Readings).Percent);
        Assert.Contains("boom", Assert.Single(snapshot.Errors));
    }

    private sealed class FakeProvider(Func<IReadOnlyList<BatteryReading>> read) : IBatteryProvider
    {
        public string Name => "Fake";
        public Task<IReadOnlyList<BatteryReading>> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(read());
    }
}
