using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Bluetooth;

internal sealed record PairedBluetoothDevice(string Address, string Name, bool? IsConnected, int? StoredBattery);

/// <summary>Danh sách thiết bị Bluetooth đã ghép đôi, đọc từ cây thiết bị của Windows.</summary>
internal static class PairedBluetoothDevices
{
    public static IReadOnlyList<PairedBluetoothDevice> GetAll()
    {
        var nodes = new[] { "BTHENUM", "BTHLE" }
            .SelectMany(DeviceNodes.GetInstanceIds)
            .Select(id => (Id: id, Address: BluetoothInstanceId.GetAddress(id), Node: DeviceNodes.Locate(id)))
            .Where(n => n.Address is not null && n.Node is not null);

        var devices = new List<PairedBluetoothDevice>();
        foreach (var group in nodes.GroupBy(n => n.Address!))
        {
            var roots = group.Where(n => BluetoothInstanceId.IsDeviceNode(n.Id)).Select(n => n.Node!.Value).ToList();
            if (roots.Count == 0)
            {
                continue;
            }

            var name = roots.Select(n => DeviceNodes.GetString(n, DevicePropertyKey.FriendlyName))
                .FirstOrDefault(n => n is not null) ?? "(không có tên)";
            var connected = roots.Select(n => DeviceNodes.GetBoolean(n, DevicePropertyKey.BluetoothConnected)).ToList();

            // Mức pin thường nằm ở node con "Hands-Free", không phải node gốc.
            var battery = group.Select(n => DeviceNodes.GetByte(n.Node!.Value, DevicePropertyKey.BluetoothBattery))
                .FirstOrDefault(b => b is not null);

            devices.Add(new PairedBluetoothDevice(
                group.Key, name, connected.Contains(true) ? true : connected.Contains(false) ? false : null, battery));
        }

        return devices;
    }
}
