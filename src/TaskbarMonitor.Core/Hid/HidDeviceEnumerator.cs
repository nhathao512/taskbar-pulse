using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Hid;

/// <summary>
/// Liệt kê thiết bị HID (chuẩn chung của chuột, phím, tai nghe USB) đang cắm.
/// Không mở thiết bị và không gửi lệnh, chỉ đọc thông tin Windows đã lưu.
/// </summary>
public static class HidDeviceEnumerator
{
    private static readonly Guid HidInterfaceClass = new("4d1e55b2-f16f-11cf-88cb-001111000030");

    public static IReadOnlyList<HidDeviceInfo> GetPresentDevices() =>
        DeviceNodes.GetPresentInterfaces(HidInterfaceClass)
            .Select(ReadInterface)
            .OfType<(UsbId Id, string? BusName, string Kind)>()
            .GroupBy(i => i.Id)
            .Select(g => new HidDeviceInfo(
                g.Key,
                g.Select(i => i.BusName).FirstOrDefault(n => n is not null) ?? "(thiết bị không báo tên)",
                g.Select(i => i.Kind).Distinct().Order().ToList()))
            .OrderBy(d => d.Id.ToString())
            .ToList();

    /// <summary>Mã các thiết bị HID đang cắm. Rẻ hơn <see cref="GetPresentDevices"/> vì không đọc tên.</summary>
    public static IReadOnlySet<UsbId> GetPresentIds() => GetInterfaces().Select(i => i.Id).ToHashSet();

    /// <summary>Đường dẫn các kênh HID của một thiết bị. Một thiết bị thường có nhiều kênh.</summary>
    internal static IReadOnlyList<string> GetInterfacePaths(UsbId id) =>
        GetInterfaces().Where(i => i.Id == id).Select(i => i.Path).ToList();

    /// <summary>Mọi kênh HID đang có, kèm mã thiết bị.</summary>
    internal static IReadOnlyList<(UsbId Id, string Path)> GetInterfaces() =>
        DeviceNodes.GetPresentInterfaces(HidInterfaceClass)
            .Select(path => (Id: UsbId.Parse(DeviceNodes.GetInterfaceString(path, DevicePropertyKey.InstanceId)), Path: path))
            .Where(i => i.Id is not null)
            .Select(i => (i.Id!.Value, i.Path))
            .ToList();

    private static (UsbId Id, string? BusName, string Kind)? ReadInterface(string path)
    {
        var instanceId = DeviceNodes.GetInterfaceString(path, DevicePropertyKey.InstanceId);
        if (UsbId.Parse(instanceId) is not { } id || DeviceNodes.Locate(instanceId!) is not { } node)
        {
            return null;
        }

        var kind = DeviceNodes.GetString(node, DevicePropertyKey.Description) ?? "HID";
        return (id, FindBusName(node, id), kind);
    }

    /// <summary>Tên do thiết bị tự báo nằm ở node cha, nên đi ngược lên khi vẫn cùng VID/PID.</summary>
    private static string? FindBusName(uint node, UsbId id)
    {
        string? name = null;
        for (uint? current = node; current is { } value; current = DeviceNodes.GetParent(value))
        {
            if (UsbId.Parse(DeviceNodes.GetString(value, DevicePropertyKey.InstanceId)) != id)
            {
                break;
            }

            name = DeviceNodes.GetString(value, DevicePropertyKey.BusReportedDescription) ?? name;
        }

        return name;
    }
}
