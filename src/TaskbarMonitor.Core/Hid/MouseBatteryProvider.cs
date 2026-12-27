using TaskbarMonitor.Core.Battery;
using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Hid;

/// <summary>Đọc pin chuột 2.4GHz của các hãng có trong <see cref="MouseCatalog"/>.</summary>
public sealed class MouseBatteryProvider : IBatteryProvider
{
    public string Name => "Chuột 2.4GHz";

    public async Task<IReadOnlyList<BatteryReading>> ReadAsync(CancellationToken cancellationToken)
    {
        var connected = HidDeviceEnumerator.GetInterfaces()
            .Where(i => MouseCatalog.Dongles.ContainsKey(i.Id)).GroupBy(i => i.Id);
        return await Task.WhenAll(connected.Select(
            dongle => ReadDongleAsync(dongle.Key, dongle.Select(i => i.Path), cancellationToken)));
    }

    private static async Task<BatteryReading> ReadDongleAsync(
        UsbId id, IEnumerable<string> paths, CancellationToken cancellationToken)
    {
        var (name, protocol) = MouseCatalog.Dongles[id];
        var key = $"hid:{id}";

        var channels = paths
            .Select(path => HidChannel.GetCapabilities(path) is { } caps ? new HidChannelInfo(path, caps) : null)
            .OfType<HidChannelInfo>().Where(protocol.IsChannel).ToList();
        if (channels.Count == 0)
        {
            return Unavailable("Dongle không có kênh đọc pin đã xác nhận, không gửi lệnh");
        }

        string? error = null;
        foreach (var channel in channels)
        {
            try
            {
                switch (await ReadChannelAsync(channel, protocol, cancellationToken))
                {
                    case { Percent: { } percent } reply:
                        return BatteryReading.FromPercent(key, name, protocol.Brand, percent, isCurrent: true,
                            isConnected: true, protocol.Note) with { IsCharging = reply.IsCharging };
                    case not null:
                        return Unavailable("Chuột đang ngủ hoặc tắt");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error = $"Không mở được dongle: {ex.Message}";
            }
        }

        return Unavailable(error ?? "Chuột không trả lời (có thể đang ngủ hoặc tắt)");

        BatteryReading Unavailable(string reason) =>
            BatteryReading.Unavailable(key, name, protocol.Brand, isConnected: null, reason);
    }

    private static async Task<MouseReply?> ReadChannelAsync(
        HidChannelInfo channel, MouseProtocol protocol, CancellationToken cancellationToken)
    {
        var caps = channel.Capabilities;
        if (protocol.Transport == HidTransport.Feature)
        {
            using var feature = HidFeatureChannel.Open(channel.Path);
            return feature is null ? null : await MouseBatteryReader.ReadAsync(
                new HidFeatureExchange(feature, caps.FeatureLength, protocol.Attempts, protocol.Polls, protocol.PollInterval),
                protocol, cancellationToken);
        }

        await using var exchange = new HidExchange(
            channel.Path, protocol.Timeout, protocol.Attempts, caps.OutputLength, caps.InputLength);
        return await MouseBatteryReader.ReadAsync(exchange, protocol, cancellationToken);
    }
}
