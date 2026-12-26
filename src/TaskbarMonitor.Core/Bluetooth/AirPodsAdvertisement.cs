namespace TaskbarMonitor.Core.Bluetooth;

/// <summary>
/// Giải mã phần không mã hóa trong gói quảng bá BLE của AirPods. Mức pin chỉ chính xác tới 10%.
/// Định dạng do cộng đồng giải mã, không phải tài liệu của Apple:
/// https://github.com/furiousMAC/continuity/blob/master/messages/proximity_pairing.md
/// </summary>
public sealed record AirPodsAdvertisement(ushort Model, int? Left, int? Right, int? Case)
{
    public const ushort AppleCompanyId = 0x004C;

    private const byte ProximityPairingType = 0x07;
    private const byte PayloadLength = 0x19;
    private const byte PairedPrefix = 0x01;

    /// <summary>Tai yếu hơn trong hai tai; null nếu cả hai không báo pin.</summary>
    public int? LowestEarbud => Left is { } l && Right is { } r ? Math.Min(l, r) : Left ?? Right;

    /// <param name="data">Dữ liệu nhà sản xuất, không gồm 2 byte mã công ty.</param>
    public static AirPodsAdvertisement? Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < 2 + PayloadLength || data[0] != ProximityPairingType
            || data[1] != PayloadLength || data[2] != PairedPrefix)
        {
            return null;
        }

        var model = (ushort)((data[3] << 8) | data[4]);
        var high = ToPercent(data[6] >> 4);
        var low = ToPercent(data[6] & 0x0F);
        // Bit 0x20 cho biết tai nào đang phát gói tin; tai còn lại đổi chỗ trong byte pin.
        var isLeftPrimary = (data[5] & 0x20) != 0;

        return new AirPodsAdvertisement(
            model, isLeftPrimary ? low : high, isLeftPrimary ? high : low, ToPercent(data[7] & 0x0F));
    }

    // 0-10 tương ứng 0-100%; giá trị khác nghĩa là không có số liệu.
    private static int? ToPercent(int nibble) => nibble <= 10 ? nibble * 10 : null;
}

public sealed record AirPodsSighting(ulong Address, short Rssi, AirPodsAdvertisement Data);

public static class AirPodsSelector
{
    /// <summary>RSSI là cường độ sóng (dBm), càng gần 0 càng gần máy. Yếu hơn mức này coi như của người khác.</summary>
    public const short MinimumRssi = -70;

    /// <summary>
    /// Gói tin dùng địa chỉ ngẫu nhiên nên không biết chắc là của ai.
    /// Chỉ chọn khi có đúng một AirPods ở gần; nhiều hơn thì trả null thay vì đoán.
    /// </summary>
    public static AirPodsAdvertisement? Select(IEnumerable<AirPodsSighting> sightings, out string? failureReason)
    {
        var nearby = sightings
            .Where(s => s.Rssi >= MinimumRssi && s.Data.LowestEarbud is not null)
            .GroupBy(s => s.Address)
            .Select(g => g.Last().Data)
            .Distinct()
            .ToList();

        failureReason = nearby.Count switch
        {
            0 => "Không thấy AirPods phát tín hiệu pin ở gần (thử mở nắp hộp)",
            1 => null,
            _ => "Có nhiều AirPods ở gần, không phân biệt được cái nào là của bạn",
        };
        return nearby.Count == 1 ? nearby[0] : null;
    }
}
