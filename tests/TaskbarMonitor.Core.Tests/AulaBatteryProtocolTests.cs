using TaskbarMonitor.Core.Hid;

namespace TaskbarMonitor.Core.Tests;

public class AulaBatteryProtocolTests
{
    private static byte[] Reply(byte command, byte percent, byte flags, byte length = 2)
    {
        var frame = new byte[20];
        byte[] header = [0x13, command, 0x01, 0x00, length, percent, flags];
        header.CopyTo(frame, 0);
        frame[19] = (byte)header.Sum(b => b);
        return frame;
    }

    [Fact]
    public void Request_IsExactlyTheConfirmedReadBatteryFrame()
    {
        var expected = new byte[20];
        (expected[0], expected[1], expected[2], expected[19]) = (0x13, 0x4A, 0x01, 0x5E);
        Assert.Equal(expected, AulaBatteryProtocol.CreateBatteryRequest());
    }

    [Theory]
    [InlineData(0x01, false)]
    [InlineData(0x10, true)]
    [InlineData(0x11, true)]
    public void Reply_ReadsPercentAndPower(byte flags, bool isPowered) =>
        Assert.Equal(new AulaBattery(82, isPowered), AulaBatteryProtocol.ParseBatteryReply(Reply(0x4A, 82, flags)));

    [Fact]
    public void Reply_RejectsInvalidFrames()
    {
        Assert.Null(AulaBatteryProtocol.ParseBatteryReply(Reply(0x05, 82, 1)));
        Assert.Null(AulaBatteryProtocol.ParseBatteryReply(Reply(0x4A, 0, 1)));
        Assert.Null(AulaBatteryProtocol.ParseBatteryReply(Reply(0x4A, 101, 1)));
        Assert.Null(AulaBatteryProtocol.ParseBatteryReply(Reply(0x4A, 82, 1, length: 0)));
        Assert.Null(AulaBatteryProtocol.ParseBatteryReply(Reply(0x4A, 82, 1).AsSpan(0, 10)));

        var corrupted = Reply(0x4A, 82, 1);
        corrupted[5] = 83; // Checksum không còn khớp.
        Assert.Null(AulaBatteryProtocol.ParseBatteryReply(corrupted));
    }
}
