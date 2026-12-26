using System.Runtime.InteropServices;
using System.Text;

namespace TaskbarMonitor.Core.Native;

/// <summary>Khóa định danh một thuộc tính của thiết bị trong Windows (cấu trúc DEVPROPKEY).</summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly struct DevicePropertyKey(string category, uint id)
{
    private readonly Guid _category = new(category);
    private readonly uint _id = id;

    public static readonly DevicePropertyKey FriendlyName = new("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
    public static readonly DevicePropertyKey Description = new("a45c254e-df1c-4efd-8020-67d146a850e0", 2);
    public static readonly DevicePropertyKey BusReportedDescription = new("540b947e-8b40-45bc-a8a2-6a0b894cbda2", 4);
    public static readonly DevicePropertyKey InstanceId = new("78c34fc8-104a-4aca-9ea4-524d52996e57", 256);

    // Hai khóa này không có trong tài liệu chính thức của Microsoft, nhưng Windows dùng cho thiết bị Bluetooth.
    public static readonly DevicePropertyKey BluetoothBattery = new("104ea319-6ee2-4701-bd47-8ddbf425bbe5", 2);
    public static readonly DevicePropertyKey BluetoothConnected = new("83da6326-97a6-4088-9453-a1923f573b29", 15);
}

/// <summary>
/// Đọc cây thiết bị của Windows (thứ bạn thấy trong Device Manager) qua cfgmgr32.dll.
/// P/Invoke là cách C# gọi hàm C trong DLL; LibraryImport sinh code chuyển đổi dữ liệu lúc build.
/// Chỉ đọc dữ liệu Windows đã có sẵn, không gửi gì tới thiết bị.
/// </summary>
internal static unsafe partial class DeviceNodes
{
    private const uint Success = 0;
    private const uint FilterByEnumerator = 0x1;
    private const uint LocatePhantom = 0x1; // Gồm cả thiết bị đang không kết nối.
    private const uint TypeByte = 0x03;
    private const uint TypeBoolean = 0x11;
    private const uint TypeString = 0x12;

    /// <param name="enumerator">Nhánh của cây thiết bị, ví dụ "BTHENUM" (Bluetooth Classic) hoặc "BTHLE".</param>
    public static IReadOnlyList<string> GetInstanceIds(string enumerator)
    {
        if (CM_Get_Device_ID_List_SizeW(out var length, enumerator, FilterByEnumerator) != Success || length == 0)
        {
            return []; // Nhánh không tồn tại, ví dụ máy không có Bluetooth.
        }

        var buffer = new char[length];
        fixed (char* pointer = buffer)
        {
            return CM_Get_Device_ID_ListW(enumerator, pointer, length, FilterByEnumerator) == Success
                ? SplitMultiString(buffer) : [];
        }
    }

    public static IReadOnlyList<string> GetPresentInterfaces(Guid interfaceClass)
    {
        if (CM_Get_Device_Interface_List_SizeW(out var length, in interfaceClass, null, 0) != Success || length == 0)
        {
            return [];
        }

        var buffer = new char[length];
        fixed (char* pointer = buffer)
        {
            return CM_Get_Device_Interface_ListW(in interfaceClass, null, pointer, length, 0) == Success
                ? SplitMultiString(buffer) : [];
        }
    }

    public static uint? Locate(string instanceId) =>
        CM_Locate_DevNodeW(out var node, instanceId, LocatePhantom) == Success ? node : null;

    public static uint? GetParent(uint node) =>
        CM_Get_Parent(out var parent, node, 0) == Success ? parent : null;

    public static byte? GetByte(uint node, DevicePropertyKey key) =>
        Read(node, key) is (TypeByte, { Length: >= 1 } data) ? data[0] : null;

    public static bool? GetBoolean(uint node, DevicePropertyKey key) =>
        Read(node, key) is (TypeBoolean, { Length: >= 1 } data) ? data[0] != 0 : null;

    public static string? GetString(uint node, DevicePropertyKey key) => ToText(Read(node, key));

    public static string? GetInterfaceString(string interfacePath, DevicePropertyKey key)
    {
        var buffer = new byte[1024];
        var size = (uint)buffer.Length;
        fixed (byte* pointer = buffer)
        {
            return CM_Get_Device_Interface_PropertyW(interfacePath, in key, out var type, pointer, ref size, 0) == Success
                ? ToText((type, buffer[..(int)size])) : null;
        }
    }

    private static (uint Type, byte[] Data)? Read(uint node, DevicePropertyKey key)
    {
        var buffer = new byte[1024];
        var size = (uint)buffer.Length;
        fixed (byte* pointer = buffer)
        {
            return CM_Get_DevNode_PropertyW(node, in key, out var type, pointer, ref size, 0) == Success
                ? (type, buffer[..(int)size]) : null;
        }
    }

    private static string? ToText((uint Type, byte[] Data)? property)
    {
        if (property is not (TypeString, var data))
        {
            return null;
        }

        var text = Encoding.Unicode.GetString(data).TrimEnd('\0').Trim();
        return text.Length > 0 ? text : null;
    }

    // Win32 trả danh sách dạng "a\0b\0\0": các chuỗi ngăn nhau bằng ký tự null.
    private static string[] SplitMultiString(char[] buffer) =>
        new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CM_Get_Device_ID_List_SizeW(out uint length, string? filter, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CM_Get_Device_ID_ListW(string? filter, char* buffer, uint length, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CM_Locate_DevNodeW(out uint node, string instanceId, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_Parent(out uint parent, uint node, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_DevNode_PropertyW(
        uint node, in DevicePropertyKey key, out uint type, byte* buffer, ref uint size, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CM_Get_Device_Interface_List_SizeW(
        out uint length, in Guid interfaceClass, string? instanceId, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CM_Get_Device_Interface_ListW(
        in Guid interfaceClass, string? instanceId, char* buffer, uint length, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CM_Get_Device_Interface_PropertyW(
        string interfacePath, in DevicePropertyKey key, out uint type, byte* buffer, ref uint size, uint flags);
}
