using System.Text.RegularExpressions;

namespace TaskbarMonitor.Core.Bluetooth;

/// <summary>Lấy địa chỉ Bluetooth (12 ký tự hex) từ mã thiết bị của Windows.</summary>
public static partial class BluetoothInstanceId
{
    /// <summary>true nếu là node gốc của thiết bị (BTHENUM\DEV_...), không phải node dịch vụ con.</summary>
    public static bool IsDeviceNode(string instanceId) => DeviceNodeRegex().IsMatch(instanceId);

    public static string? GetAddress(string instanceId)
    {
        var match = DeviceNodeRegex().Match(instanceId);
        if (!match.Success)
        {
            match = ServiceNodeRegex().Match(instanceId);
        }

        // Dịch vụ do chính máy tính cung cấp có địa chỉ toàn số 0.
        return match.Success && match.Groups[1].Value != "000000000000"
            ? match.Groups[1].Value.ToUpperInvariant() : null;
    }

    public static string ToDeviceKey(string address) => $"bt:{address}";

    // GeneratedRegex: regex được biên dịch lúc build, khởi động nhanh hơn "new Regex".
    [GeneratedRegex(@"^BTH(?:ENUM|LE)\\DEV_([0-9A-F]{12})", RegexOptions.IgnoreCase)]
    private static partial Regex DeviceNodeRegex();

    [GeneratedRegex(@"^BTHENUM\\\{.*&([0-9A-F]{12})_[^\\]*$", RegexOptions.IgnoreCase)]
    private static partial Regex ServiceNodeRegex();
}
