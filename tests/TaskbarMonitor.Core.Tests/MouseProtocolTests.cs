using TaskbarMonitor.Core.Battery;
using TaskbarMonitor.Core.Hid;
using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Tests;

public class MouseProtocolTests
{
    [Fact]
    public void Compx_RequestIsExactlyTheConfirmedFrame()
    {
        var expected = new byte[17];
        (expected[0], expected[1], expected[16]) = (0x08, 0x04, 0x49);
        Assert.Equal(expected, CompxBatteryProtocol.CreateBatteryRequest());
    }

    private static byte[] CompxReply(byte command, byte percent, byte status = 0, byte charging = 0)
    {
        byte[] frame = [0x08, command, status, 0, 0, 2, percent, charging, 0x0F, 0xC6, 0, 0, 0, 0, 0, 0, 0];
        frame[16] = (byte)(0x55 - frame.Sum(b => b));
        return frame;
    }

    [Fact]
    public void Compx_ParsesOnlyValidReplies()
    {
        Assert.Equal((85, false), CompxBatteryProtocol.ParseBatteryReply(CompxReply(0x04, 85)));
        Assert.Equal((85, true), CompxBatteryProtocol.ParseBatteryReply(CompxReply(0x04, 85, charging: 1)));
        Assert.Null(CompxBatteryProtocol.ParseBatteryReply(CompxReply(0x03, 85)));
        Assert.Null(CompxBatteryProtocol.ParseBatteryReply(CompxReply(0x04, 85, status: 1)));
        Assert.Null(CompxBatteryProtocol.ParseBatteryReply(CompxReply(0x04, 0)));
        Assert.Null(CompxBatteryProtocol.ParseBatteryReply(CompxReply(0x04, 101)));

        var corrupted = CompxReply(0x04, 85);
        corrupted[6] = 84;
        Assert.Null(CompxBatteryProtocol.ParseBatteryReply(corrupted));
    }

    [Fact]
    public void Razer_RequestHasConfirmedLayoutAndChecksum()
    {
        var request = RazerBatteryProtocol.CreateBatteryRequest(0x1F);
        Assert.Equal(91, request.Length);
        Assert.Equal([0, 0, 0x1F, 0, 0, 0, 2, 0x07, 0x80, 0], request[..10]);
        Assert.Equal(2 ^ 0x07 ^ 0x80, request[89]);
        Assert.Equal(0, request[90]);
    }

    [Theory]
    [InlineData(0x02, 255, 100)]
    [InlineData(0x02, 128, 50)]
    [InlineData(0x02, 0, null)]    // Đang ngủ.
    [InlineData(0x01, 128, null)]  // Đang bận.
    [InlineData(0x04, 128, null)]  // Hết giờ.
    public void Razer_ParsesOnlySuccessfulReplies(byte status, byte level, int? expected)
    {
        var reply = RazerBatteryProtocol.CreateBatteryRequest(0x1F);
        reply[1] = status;
        reply[10] = level;
        reply[89] ^= level;
        Assert.Equal(expected, RazerBatteryProtocol.ParseBatteryReply(reply));

        reply[89] ^= 1; // Checksum sai.
        Assert.Null(RazerBatteryProtocol.ParseBatteryReply(reply));
    }

    [Theory]
    [InlineData(4200, 100)]
    [InlineData(4060, 85)]
    [InlineData(3500, 0)]
    [InlineData(3400, 0)]
    [InlineData(0, null)]
    [InlineData(9000, null)]
    public void Logitech_EstimatesPercentFromVoltage(int millivolts, int? expected) =>
        Assert.Equal(expected, LogitechBatteryReader.EstimatePercent(millivolts));

    [Fact]
    public async Task Logitech_ReadsNameAndUnifiedBattery()
    {
        var device = new FakeLogitech { Name = "G PRO X SUPERLIGHT 2", Features = { [0x1004] = [64, 4, 0] } };
        Assert.Equal(new LogitechDevice("G PRO X SUPERLIGHT 2", 64, false, false), await Read(device));
    }

    [Fact]
    public async Task Logitech_FallsBackToOlderFeatures()
    {
        Assert.Equal(new LogitechDevice(null, 50, true, false),
            await Read(new FakeLogitech { Features = { [0x1000] = [50, 40, 1] } }));
        Assert.Equal(new LogitechDevice(null, 80, true, true),
            await Read(new FakeLogitech { Features = { [0x1001] = [0x0F, 0xB4, 0x80] } }));
    }

    [Fact]
    public async Task Logitech_NoPercent_IsNullNotZero()
    {
        Assert.Null((await Read(new FakeLogitech { Features = { [0x1004] = [0, 4, 0] } }))!.Percent);
        Assert.Null((await Read(new FakeLogitech()))!.Percent);
    }

    [Fact]
    public async Task Logitech_SleepingDevice_ReturnsNullAfterOneQuestion()
    {
        var device = new FakeLogitech { IsAsleep = true };
        Assert.Null(await Read(device));
        Assert.Single(device.Requests);
    }

    [Fact]
    public async Task Logitech_OnlySendsReadFunctions()
    {
        var device = new FakeLogitech { Name = "Mouse", Features = { [0x1001] = [0x0F, 0xB4, 0] } };
        await Read(device);
        Assert.All(device.Requests, r => Assert.True(
            r is [0x11, 1, _, 0x0A or 0x1A, ..], $"Lệnh lạ: {Convert.ToHexString(r)}"));
    }

    [Fact]
    public void History_SleepingDevice_KeepsKnownName()
    {
        var history = new DeviceHistory([new KnownDevice("k", "Logitech G502", 70, null)]);
        var asleep = BatteryReading.Unavailable("k", "Thiết bị Logitech Lightspeed", "X", null, "ngủ");
        Assert.Equal("Logitech G502", Assert.Single(history.Apply([asleep], true, DateTimeOffset.Now)).Name);
    }

    private static Task<LogitechDevice?> Read(FakeLogitech device) =>
        new LogitechBatteryReader(device).ReadAsync(slot: 1, CancellationToken.None);

    /// <summary>Thiết bị HID++ giả lập: mỗi feature có index riêng, hỏi feature không có thì nhận index 0.</summary>
    private sealed class FakeLogitech : IHidExchange
    {
        public Dictionary<ushort, byte[]> Features { get; } = [];
        public string? Name { get; init; }
        public bool IsAsleep { get; init; }
        public List<byte[]> Requests { get; } = [];

        public Task<byte[]?> SendAsync(byte[] request, Func<byte[], bool> isReply, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (IsAsleep)
            {
                return Task.FromResult<byte[]?>(null);
            }

            var order = new List<ushort> { 0x0005, 0x1000, 0x1001, 0x1004 };
            byte[] data;
            if (request[2] == 0)
            {
                var feature = (ushort)((request[4] << 8) | request[5]);
                var exists = feature == 0x0005 ? Name is not null : Features.ContainsKey(feature);
                data = [exists ? (byte)(order.IndexOf(feature) + 1) : (byte)0];
            }
            else if (order[request[2] - 1] == 0x0005)
            {
                data = request[3] >> 4 == 0
                    ? [(byte)Name!.Length]
                    : [.. Name!.Skip(request[4]).Take(16).Select(c => (byte)c)];
            }
            else
            {
                data = Features[order[request[2] - 1]];
            }

            var reply = new byte[20];
            request.AsSpan(0, 4).CopyTo(reply);
            data.CopyTo(reply, 4);
            Assert.True(isReply(reply));

            var foreign = (byte[])reply.Clone();
            foreign[3] ^= 0x01; // Trả lời cho phần mềm khác.
            Assert.False(isReply(foreign));
            return Task.FromResult<byte[]?>(reply);
        }
    }
}
