namespace TaskbarMonitor.Core.Battery;

/// <summary>Một nguồn đọc pin. Thêm hãng mới = thêm một class triển khai interface này.</summary>
public interface IBatteryProvider
{
    string Name { get; }

    Task<IReadOnlyList<BatteryReading>> ReadAsync(CancellationToken cancellationToken);
}
