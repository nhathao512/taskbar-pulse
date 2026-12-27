namespace TaskbarMonitor.Core.Battery;

public enum BatteryStatus
{
    /// <summary>Không đọc được pin. Percent luôn là null.</summary>
    Unavailable,
    /// <summary>Số cũ Windows còn lưu; thiết bị đang ngắt kết nối.</summary>
    LastKnown,
    /// <summary>Số do thiết bị đang hoạt động báo về.</summary>
    Current,
}

/// <summary>
/// Kết quả đọc pin của một thiết bị. "record" là class bất biến, so sánh theo giá trị.
/// Constructor private: chỉ tạo được qua các hàm bên dưới, nên không thể có số pin sai trạng thái.
/// </summary>
public sealed record BatteryReading
{
    private BatteryReading() { }

    /// <summary>Khóa ổn định, ví dụ "bt:AABBCCDDEEFF" hoặc "hid:373B:133F".</summary>
    public required string DeviceKey { get; init; }
    public required string Name { get; init; }
    public required string Source { get; init; }
    public int? Percent { get; private init; }
    public BatteryStatus Status { get; private init; }
    /// <summary>null = không xác định được, ví dụ dongle cắm nhưng không rõ chuột có bật không.</summary>
    public bool? IsConnected { get; init; }
    public string? Note { get; init; }
    /// <summary>true chỉ khi thiết bị tự báo đang sạc. false gồm cả trường hợp không biết.</summary>
    public bool IsCharging { get; init; }
    /// <summary>Lần cuối thiết bị báo mức pin này; null nếu không biết.</summary>
    public DateTimeOffset? ReadAt { get; init; }

    public static BatteryReading FromPercent(
        string deviceKey, string name, string source, int percent, bool isCurrent, bool? isConnected, string? note = null)
    {
        if (percent is < 0 or > 100)
        {
            return Unavailable(deviceKey, name, source, isConnected, $"Giá trị pin không hợp lệ: {percent}");
        }

        return new BatteryReading
        {
            DeviceKey = deviceKey,
            Name = name,
            Source = source,
            Percent = percent,
            Status = isCurrent ? BatteryStatus.Current : BatteryStatus.LastKnown,
            IsConnected = isConnected,
            Note = note,
        };
    }

    public static BatteryReading Unavailable(
        string deviceKey, string name, string source, bool? isConnected, string reason) => new()
        {
            DeviceKey = deviceKey,
            Name = name,
            Source = source,
            Status = BatteryStatus.Unavailable,
            IsConnected = isConnected,
            Note = reason,
        };
}
