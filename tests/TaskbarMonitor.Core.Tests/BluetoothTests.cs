using TaskbarMonitor.Core.Bluetooth;

namespace TaskbarMonitor.Core.Tests;

public class BluetoothTests
{
    [Theory]
    [InlineData(@"BTHENUM\DEV_AABBCCDDEEFF\7&4AF2E5&0&BLUETOOTHDEVICE_AABBCCDDEEFF", "AABBCCDDEEFF", true)]
    [InlineData(@"BTHLE\DEV_aabbccddeeff\8&1", "AABBCCDDEEFF", true)]
    [InlineData(@"BTHENUM\{0000111E-0000-1000-8000-00805F9B34FB}_LOCALMFG&0002\7&4AF2E5&0&AABBCCDDEEFF_C00000000", "AABBCCDDEEFF", false)]
    [InlineData(@"BTHENUM\{0000111E-0000-1000-8000-00805F9B34FB}_LOCALMFG&0000\7&4AF2E5&0&000000000000_00000000", null, false)]
    [InlineData(@"USB\VID_373B&PID_133F\1", null, false)]
    public void InstanceId_Parses(string id, string? address, bool isDeviceNode)
    {
        Assert.Equal(address, BluetoothInstanceId.GetAddress(id));
        Assert.Equal(isDeviceNode, BluetoothInstanceId.IsDeviceNode(id));
    }

    private static byte[] Packet(byte status, byte pods, byte chargingAndCase)
    {
        var data = new byte[27];
        byte[] header = [0x07, 0x19, 0x01, 0x0E, 0x20, status, pods, chargingAndCase];
        header.CopyTo(data, 0);
        return data;
    }

    [Theory]
    [InlineData(0x20, 80, 90)]
    [InlineData(0x00, 90, 80)]
    public void AirPods_DecodesSidesByPrimaryBit(byte status, int left, int right)
    {
        var result = AirPodsAdvertisement.Parse(Packet(status, 0x98, 0x37))!;
        Assert.Equal(new AirPodsAdvertisement(0x0E20, left, right, 70), result);
        Assert.Equal(80, result.LowestEarbud);
    }

    [Fact]
    public void AirPods_UnknownNibble_IsNullNotNumber()
    {
        var result = AirPodsAdvertisement.Parse(Packet(0x20, 0xFF, 0x0F))!;
        Assert.Null(result.LowestEarbud);
        Assert.Null(result.Case);
    }

    [Fact]
    public void AirPods_RejectsOtherPackets()
    {
        var pairingMode = Packet(0x20, 0x98, 0x37);
        pairingMode[2] = 0x00;
        Assert.Null(AirPodsAdvertisement.Parse(pairingMode));
        Assert.Null(AirPodsAdvertisement.Parse(Packet(0x20, 0x98, 0x37).AsSpan(0, 10)));
        Assert.Null(AirPodsAdvertisement.Parse([0x10, 0x05, 0x01]));
        Assert.Null(AirPodsAdvertisement.Parse([]));
    }

    private static AirPodsSighting Seen(ulong address, short rssi, byte pods) =>
        new(address, rssi, AirPodsAdvertisement.Parse(Packet(0x20, pods, 0x07))!);

    [Fact]
    public void Selector_IgnoresWeakSignal()
    {
        Assert.Equal(80, AirPodsSelector.Select([Seen(1, -50, 0x88), Seen(2, -90, 0x11)], out _)!.LowestEarbud);
        Assert.Null(AirPodsSelector.Select([Seen(2, -90, 0x11)], out var reason));
        Assert.NotNull(reason);
    }

    [Fact]
    public void Selector_RefusesToGuessBetweenTwoNearbyDevices()
    {
        Assert.Null(AirPodsSelector.Select([Seen(1, -50, 0x88), Seen(2, -55, 0x11)], out var reason));
        Assert.Contains("nhiều AirPods", reason);
    }

    [Fact]
    public void Selector_UsesLatestPacketOfSameDevice() =>
        Assert.Equal(70, AirPodsSelector.Select([Seen(1, -50, 0x88), Seen(1, -50, 0x77)], out _)!.LowestEarbud);
}
