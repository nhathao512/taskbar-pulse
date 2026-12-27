using TaskbarMonitor.Core.Hid;

namespace TaskbarMonitor.Core.Tests;

public class AtkBatteryProtocolTests
{
    [Fact]
    public void Request_IsExactlyTheConfirmedReadBatteryFrame()
    {
        var expected = new byte[64];
        byte[] header = [0x08, 0x7D, 0x72, 0x02, 0x00, 0x01, 0x07, 0x01];
        header.CopyTo(expected, 0);
        Assert.Equal(expected, AtkBatteryProtocol.CreateBatteryRequest());
    }

    [Fact]
    public void ChargingRequest_IsExactlyTheConfirmedReadFrame()
    {
        Assert.Equal([0x08, 0x85, 0x72, 0x02, 0x00, 0x01, 0x0F, 0x01], AtkBatteryProtocol.CreateChargingRequest()[..8]);
        Assert.Equal([0x08, 0x84, 0x72, 0x02, 0x00, 0x00, 0x0F, 0x01], AtkBatteryProtocol.CreateChargingRequest(isOnCable: true)[..8]);
        Assert.Equal([0x08, 0x7C, 0x72, 0x02, 0x00, 0x00, 0x07, 0x01], AtkBatteryProtocol.CreateBatteryRequest(isOnCable: true)[..8]);
    }

    [Theory]
    [InlineData("08720005000F0100FA0E", false)] // Gói thật ghi từ ATK VXE R1 SE+ khi không sạc.
    [InlineData("08720005000F0101FA0E", true)]
    [InlineData("087200050007013CFA0E", null)]  // Trả lời của lệnh hỏi % pin.
    [InlineData("0872FF05000F0101FA0E", null)]
    public void ChargingReply_IsParsed(string hex, bool? expected) =>
        Assert.Equal(expected, AtkBatteryProtocol.ParseChargingReply(Convert.FromHexString(hex)));

    [Theory]
    [InlineData(new byte[] { 0x08, 0x72, 0x00, 0x3B, 0x00, 0x07, 0x01, 0x64, 0x30, 0x11 }, 100)] // Gói thật do atkctl ghi lại.
    [InlineData(new byte[] { 0x08, 0x72, 0x00, 0x00, 0x01, 0x07, 0x03, 0x52, 0xC6, 0x0F }, 82)]
    [InlineData(new byte[] { 0x08, 0x73, 0x00, 0x00, 0x01, 0x07, 0x01, 0x52 }, null)] // Sự kiện, không phải trả lời.
    [InlineData(new byte[] { 0x08, 0x72, 0xFF, 0x00, 0x01, 0x07, 0x01, 0x52 }, null)] // Bị từ chối.
    [InlineData(new byte[] { 0x08, 0x72, 0x00, 0x00, 0x01, 0x0F, 0x01, 0x01 }, null)] // Trả lời lệnh khác.
    [InlineData(new byte[] { 0x08, 0x72, 0x00, 0x00, 0x01, 0x07, 0x00, 0x52 }, null)] // Không có dữ liệu.
    [InlineData(new byte[] { 0x08, 0x72, 0x00, 0x00, 0x01, 0x07, 0x01, 0x00 }, null)]
    [InlineData(new byte[] { 0x08, 0x72, 0x00, 0x00, 0x01, 0x07, 0x01, 0x65 }, null)]
    [InlineData(new byte[] { 0x08, 0x72, 0x00 }, null)]
    public void Reply_ParsesOnlyValidBatteryAnswers(byte[] report, int? expected) =>
        Assert.Equal(expected, AtkBatteryProtocol.ParseBatteryReply(report));
}
