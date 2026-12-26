namespace TaskbarMonitor.Core.Settings;

public sealed record AppSettings
{
    public const int MinThreshold = 5;
    public const int MaxThreshold = 50;

    private readonly int _lowBatteryThreshold = 20;

    /// <summary>Báo khi pin xuống dưới mức này. Giá trị ngoài khoảng cho phép tự được kéo về.</summary>
    public int LowBatteryThreshold
    {
        get => _lowBatteryThreshold;
        init => _lowBatteryThreshold = Math.Clamp(value, MinThreshold, MaxThreshold);
    }

    public bool ShowOnTaskbar { get; init; } = true;

    /// <summary>Lưu thiết bị bị ẩn thay vì thiết bị được hiện, để thiết bị mới tự xuất hiện.</summary>
    public IReadOnlyList<string> HiddenDeviceKeys { get; init; } = [];
}
