using TaskbarMonitor.Core.Battery;

namespace TaskbarMonitor.App;

/// <summary>Một dòng thiết bị đã chuẩn bị sẵn chữ để hiển thị.</summary>
public sealed record DeviceRow(string Name, string Glyph, string PercentText, double Percent, string Detail, bool IsCurrent, bool IsLow, bool IsCharging)
{
    public bool HasPercent => PercentText != UnknownPercent;

    private const string UnknownPercent = "—";

    public static DeviceRow From(BatteryReading reading, int lowThreshold)
    {
        var isCurrent = reading.Status == BatteryStatus.Current;
        return new DeviceRow(
            reading.Name,
            GetGlyph(reading),
            reading.Percent is { } percent ? $"{percent}%" : UnknownPercent,
            reading.Percent ?? 0,
            Describe(reading),
            isCurrent,
            isCurrent && reading.Percent < lowThreshold && !reading.IsCharging,
            isCurrent && reading.IsCharging);
    }

    /// <summary>Ký tự biểu tượng trong font Segoe Fluent Icons có sẵn của Windows 11.</summary>
    private static string GetGlyph(BatteryReading reading)
    {
        const string mouse = "\uE962", keyboard = "\uE92E", headphones = "\uE7F6";

        // Không có nguồn nào báo loại thiết bị, nên đoán theo tên.
        if (Contains("keyboard") || Contains("AULA"))
        {
            return keyboard;
        }

        // Dongle 2.4GHz còn lại đều là chuột; Bluetooth còn lại đa số là tai nghe.
        return Contains("mouse") || reading.DeviceKey.StartsWith("hid:", StringComparison.Ordinal) ? mouse : headphones;

        bool Contains(string text) => reading.Name.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    private static string Describe(BatteryReading reading)
    {
        if (reading.Status == BatteryStatus.Unavailable)
        {
            return $"Không đọc được pin. {reading.Note}";
        }

        var connection = reading.IsConnected switch
        {
            true => "Đang kết nối",
            false => "Đã ngắt kết nối",
            null => "Không rõ kết nối",
        };

        if (reading.Status == BatteryStatus.Current)
        {
            return string.Join(" · ", new[] { connection, reading.IsCharging ? "Đang sạc" : null, reading.Note }.OfType<string>());
        }

        var age = reading.ReadAt is { } time ? $"số cũ lúc {time.ToLocalTime():HH:mm dd/MM}" : "số cũ";
        // Khi đã ngắt kết nối thì lý do không cần nhắc lại.
        return reading.IsConnected == false || reading.Note is null
            ? $"{connection} · {age}" : $"{connection} · {age}. {reading.Note}";
    }
}
