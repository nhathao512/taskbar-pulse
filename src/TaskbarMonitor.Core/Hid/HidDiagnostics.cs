using System.Text;
using TaskbarMonitor.Core.Battery;
using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Hid;

/// <summary>
/// Thông tin để người dùng gửi khi app không đọc được pin. Chỉ gồm thiết bị cắm USB:
/// thiết bị Bluetooth bị bỏ qua vì tên của chúng thường chứa tên người, mã của chúng là địa chỉ riêng.
/// </summary>
public static class HidDiagnostics
{
    /// <summary>Chỉ đọc thông tin Windows đã lưu, không gửi lệnh tới thiết bị.</summary>
    public static string Create(string appVersion, IEnumerable<BatteryReading> readings)
    {
        // Đường dẫn của thiết bị USB bắt đầu bằng "\\?\hid#vid_"; của Bluetooth thì bằng mã dịch vụ.
        var channels = HidDeviceEnumerator.GetInterfaces()
            .Where(i => i.Path.Contains("hid#vid_", StringComparison.OrdinalIgnoreCase))
            .Select(i => (i.Id, Info: HidChannel.GetCapabilities(i.Path) is { } caps ? new HidChannelInfo(i.Path, caps) : null))
            .Where(i => i.Info is not null)
            .ToLookup(i => i.Id, i => i.Info!);
        return Format(appVersion, Environment.OSVersion.Version.ToString(), readings,
            HidDeviceEnumerator.GetPresentDevices().Where(d => channels.Contains(d.Id)), channels);
    }

    internal static string Format(
        string appVersion, string windowsVersion, IEnumerable<BatteryReading> readings,
        IEnumerable<HidDeviceInfo> devices, ILookup<UsbId, HidChannelInfo> channels)
    {
        var text = new StringBuilder()
            .AppendLine($"TaskbarMonitor {appVersion}, Windows {windowsVersion}")
            .AppendLine()
            .AppendLine("Pin (thiết bị 2.4GHz):");
        foreach (var reading in readings.Where(r => r.DeviceKey.StartsWith("hid:", StringComparison.Ordinal)))
        {
            var level = reading.Percent is { } percent ? $"{percent}% ({reading.Status}{(reading.IsCharging ? ", đang sạc" : "")})" : "không đọc được";
            text.AppendLine($"- {reading.DeviceKey["hid:".Length..]} {reading.Name}: {level}. {reading.Note}".TrimEnd());
        }

        text.AppendLine().AppendLine("Thiết bị USB (usage page:usage, vào/ra/feature):");
        foreach (var device in devices)
        {
            text.AppendLine($"- {device.Id} {device.Name}");
            foreach (var channel in channels[device.Id])
            {
                var c = channel.Capabilities;
                var position = channel.Path.IndexOf("&mi_", StringComparison.OrdinalIgnoreCase);
                var number = position < 0 ? "--" : channel.Path.Substring(position + 4, 2);
                text.AppendLine($"    mi_{number} {c.UsagePage:X4}:{c.Usage:X4} {c.InputLength}/{c.OutputLength}/{c.FeatureLength}");
            }
        }

        return text.ToString();
    }
}
