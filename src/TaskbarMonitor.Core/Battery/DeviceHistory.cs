namespace TaskbarMonitor.Core.Battery;

/// <summary>Thiết bị từng thấy và mức pin cuối cùng của nó. Được lưu xuống file.</summary>
public sealed record KnownDevice(string Key, string Name, int? Percent, DateTimeOffset? ReadAt);

/// <summary>
/// Nhớ mức pin cuối của từng thiết bị, để khi ngắt kết nối vẫn hiện được số cũ.
/// Số lấy từ đây luôn mang trạng thái LastKnown, không bao giờ là Current.
/// </summary>
public sealed class DeviceHistory(IEnumerable<KnownDevice> savedDevices)
{
    private readonly Dictionary<string, KnownDevice> _devices =
        savedDevices.GroupBy(d => d.Key).ToDictionary(g => g.Key, g => g.Last());

    public IReadOnlyList<KnownDevice> Devices => _devices.Values.OrderBy(d => d.Name).ToList();

    /// <param name="isComplete">false khi có nguồn pin bị lỗi: thiết bị vắng mặt chưa chắc đã ngắt kết nối.</param>
    public IReadOnlyList<BatteryReading> Apply(
        IReadOnlyList<BatteryReading> readings, bool isComplete, DateTimeOffset now)
    {
        var result = readings.Select(r => Remember(r, now)).ToList();
        var seen = readings.Select(r => r.DeviceKey).ToHashSet();

        result.AddRange(_devices.Values.Where(d => !seen.Contains(d.Key)).Select(d => FromHistory(
            d, isComplete ? false : null, isComplete ? "Không thấy thiết bị" : "Chưa kiểm tra được thiết bị")));

        return result.OrderBy(r => r.Name).ToList();
    }

    private BatteryReading Remember(BatteryReading reading, DateTimeOffset now)
    {
        var saved = _devices.GetValueOrDefault(reading.DeviceKey);

        switch (reading.Status)
        {
            case BatteryStatus.Current:
                _devices[reading.DeviceKey] = new KnownDevice(reading.DeviceKey, reading.Name, reading.Percent, now);
                return reading with { ReadAt = now };

            case BatteryStatus.LastKnown:
                // Windows không cho biết số cũ có từ lúc nào; chỉ ghi giờ nếu chính app từng đọc đúng số đó.
                var readAt = saved?.Percent == reading.Percent ? saved?.ReadAt : null;
                _devices[reading.DeviceKey] = new KnownDevice(reading.DeviceKey, reading.Name, reading.Percent, readAt);
                return reading with { ReadAt = readAt };

            default:
                // Thiết bị ngủ thì không hỏi được tên, nên giữ tên đã biết.
                var device = new KnownDevice(reading.DeviceKey, saved?.Name ?? reading.Name, saved?.Percent, saved?.ReadAt);
                _devices[reading.DeviceKey] = device;
                return FromHistory(device, reading.IsConnected, reading.Note ?? "Không đọc được pin");
        }
    }

    private static BatteryReading FromHistory(KnownDevice device, bool? isConnected, string reason) =>
        device.Percent is { } percent
            ? BatteryReading.FromPercent(device.Key, device.Name, "Đã lưu", percent, isCurrent: false, isConnected, reason)
                with { ReadAt = device.ReadAt }
            : BatteryReading.Unavailable(device.Key, device.Name, "Đã lưu", isConnected, reason);
}
