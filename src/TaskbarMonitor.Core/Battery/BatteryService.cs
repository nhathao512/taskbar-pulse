namespace TaskbarMonitor.Core.Battery;

public sealed record BatterySnapshot(IReadOnlyList<BatteryReading> Readings, IReadOnlyList<string> Errors);

/// <summary>Chạy mọi nguồn pin song song. Một nguồn lỗi không làm hỏng các nguồn khác.</summary>
public sealed class BatteryService(IReadOnlyList<IBatteryProvider> providers)
{
    public async Task<BatterySnapshot> ReadAllAsync(CancellationToken cancellationToken)
    {
        var results = await Task.WhenAll(providers.Select(p => ReadOneAsync(p, cancellationToken)));

        return new BatterySnapshot(
            BatteryReadingMerger.Merge(results.SelectMany(r => r.Readings)),
            results.Where(r => r.Error is not null).Select(r => r.Error!).ToList());
    }

    private static async Task<(IReadOnlyList<BatteryReading> Readings, string? Error)> ReadOneAsync(
        IBatteryProvider provider, CancellationToken cancellationToken)
    {
        try
        {
            // Task.Run đưa việc sang luồng nền, để phần gọi Win32 đồng bộ không chặn UI.
            return (await Task.Run(() => provider.ReadAsync(cancellationToken), cancellationToken), null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ([], $"{provider.Name}: {ex.Message}");
        }
    }
}
