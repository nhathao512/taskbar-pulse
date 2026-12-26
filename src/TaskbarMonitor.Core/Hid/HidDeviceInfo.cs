using System.Globalization;
using System.Text.RegularExpressions;

namespace TaskbarMonitor.Core.Hid;

/// <summary>VID là mã hãng, PID là mã sản phẩm của thiết bị USB.</summary>
public readonly partial record struct UsbId(ushort VendorId, ushort ProductId)
{
    /// <summary>Nhận dạng USB ("VID_373B&amp;PID_133F") và BLE ("VID&amp;02373B_PID&amp;133F").</summary>
    public static UsbId? Parse(string? instanceId)
    {
        var match = IdRegex().Match(instanceId ?? "");
        return match.Success ? new UsbId(ToNumber(match.Groups[1]), ToNumber(match.Groups[2])) : null;
    }

    public override string ToString() => $"{VendorId:X4}:{ProductId:X4}";

    private static ushort ToNumber(Group group) =>
        ushort.Parse(group.Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"VID(?:_|&[0-9A-F]{2,4}?)([0-9A-F]{4})[&_]PID[_&]([0-9A-F]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex IdRegex();
}

/// <param name="Kinds">Loại chức năng Windows nhận ra, ví dụ "HID-compliant mouse".</param>
public sealed record HidDeviceInfo(UsbId Id, string Name, IReadOnlyList<string> Kinds);
