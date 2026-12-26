namespace TaskbarMonitor.Core.Battery;

/// <summary>Gộp kết quả của cùng một thiết bị từ nhiều nguồn: ưu tiên số hiện tại, rồi số cũ.</summary>
public static class BatteryReadingMerger
{
    public static IReadOnlyList<BatteryReading> Merge(IEnumerable<BatteryReading> readings) =>
        readings.GroupBy(r => r.DeviceKey).Select(MergeDevice).OrderBy(r => r.Name).ToList();

    private static BatteryReading MergeDevice(IGrouping<string, BatteryReading> device)
    {
        // OrderByDescending giữ nguyên thứ tự các phần tử bằng nhau, nên nguồn khai báo trước được ưu tiên.
        var best = device.OrderByDescending(r => r.Status).First();

        bool? isConnected = device.Any(r => r.IsConnected == true) ? true
            : device.Any(r => r.IsConnected == false) ? false
            : null;

        if (best.Status != BatteryStatus.Unavailable)
        {
            return best with { IsConnected = isConnected };
        }

        return best with
        {
            IsConnected = isConnected,
            Source = string.Join(" + ", device.Select(r => r.Source).Distinct()),
            Note = string.Join("; ", device.Select(r => r.Note).Where(n => n is not null).Distinct()),
        };
    }
}
