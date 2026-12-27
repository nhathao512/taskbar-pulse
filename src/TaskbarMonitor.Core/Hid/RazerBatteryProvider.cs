using TaskbarMonitor.Core.Battery;
using TaskbarMonitor.Core.Native;

namespace TaskbarMonitor.Core.Hid;

/// <summary>Đọc pin chuột Razer qua dongle 2.4GHz. Khi cắm dây, chuột đổi sang mã khác và chưa được hỗ trợ.</summary>
public sealed class RazerBatteryProvider : IBatteryProvider
{
    private const ushort Razer = 0x1532;
    private const int MaxPolls = 10;
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

    // Mã thiết bị và transaction ID theo danh sách của openrazer.
    private static readonly Dictionary<ushort, (string Name, byte TransactionId)> Mice = new()
    {
        [0x0062] = ("Razer Atheris", 0x1F),
        [0x006F] = ("Razer Lancehead Wireless", 0x1F),
        [0x0072] = ("Razer Mamba Wireless", 0x3F),
        [0x0077] = ("Razer Pro Click", 0x1F),
        [0x007B] = ("Razer Viper Ultimate", 0xFF),
        [0x007D] = ("Razer DeathAdder V2 Pro", 0x3F),
        [0x0083] = ("Razer Basilisk X HyperSpeed", 0xFF),
        [0x0088] = ("Razer Basilisk Ultimate", 0x1F),
        [0x0090] = ("Razer Naga Pro", 0x1F),
        [0x0094] = ("Razer Orochi V2", 0x1F),
        [0x009A] = ("Razer Pro Click Mini", 0x1F),
        [0x009C] = ("Razer DeathAdder V2 X HyperSpeed", 0x1F),
        [0x009F] = ("Razer Viper Mini SE", 0x1F),
        [0x00A6] = ("Razer Viper V2 Pro", 0x1F),
        [0x00A8] = ("Razer Naga V2 Pro", 0x1F),
        [0x00AB] = ("Razer Basilisk V3 Pro", 0x1F),
        [0x00B0] = ("Razer Cobra Pro", 0x1F),
        [0x00B3] = ("Chuột Razer (dongle HyperPolling)", 0x1F),
        [0x00B4] = ("Razer Naga V2 HyperSpeed", 0x1F),
        [0x00B7] = ("Razer DeathAdder V3 Pro", 0x1F),
        [0x00B8] = ("Razer Viper V3 HyperSpeed", 0x1F),
        [0x00B9] = ("Razer Basilisk V3 X HyperSpeed", 0x1F),
        [0x00BF] = ("Razer DeathAdder V4 Pro", 0x1F),
        [0x00C1] = ("Razer Viper V3 Pro", 0x1F),
        [0x00C3] = ("Razer DeathAdder V3 Pro", 0x1F),
        [0x00C5] = ("Razer DeathAdder V3 HyperSpeed", 0x1F),
        [0x00C8] = ("Razer Pro Click V2 Vertical", 0x1F),
        [0x00CD] = ("Razer Basilisk V3 Pro 35K", 0x1F),
        [0x00D1] = ("Razer Pro Click V2", 0x1F),
        [0x00D4] = ("Razer Basilisk Mobile", 0x1F),
        [0x00D7] = ("Razer Basilisk V3 Pro 35K", 0x1F),
        [0x00DB] = ("Razer Cobra HyperSpeed", 0x1F),
        [0x00DF] = ("Razer Viper V3 Pro SE", 0x1F),
        [0x00E0] = ("Razer Orochi V2", 0x1F),
        [0x00E6] = ("Razer Viper V4 Pro", 0x1F),
    };

    public string Name => "Razer 2.4GHz";

    public async Task<IReadOnlyList<BatteryReading>> ReadAsync(CancellationToken cancellationToken)
    {
        var connected = HidDeviceEnumerator.GetInterfaces()
            .Where(i => i.Id.VendorId == Razer && Mice.ContainsKey(i.Id.ProductId)).GroupBy(i => i.Id);
        return await Task.WhenAll(connected.Select(
            mouse => ReadMouseAsync(mouse.Key, mouse.Select(i => i.Path).ToList(), cancellationToken)));
    }

    private async Task<BatteryReading> ReadMouseAsync(
        UsbId id, IReadOnlyList<string> paths, CancellationToken cancellationToken)
    {
        var (name, transactionId) = Mice[id.ProductId];
        var channels = paths
            .Where(p => HidChannel.GetCapabilities(p)?.FeatureLength == RazerBatteryProtocol.ReportLength).ToList();
        if (channels.Count == 0)
        {
            return Unavailable("Dongle không có kênh đọc pin đã xác nhận, không gửi lệnh");
        }

        foreach (var channel in channels)
        {
            if (await QueryAsync(channel, transactionId, cancellationToken) is { } percent)
            {
                return BatteryReading.FromPercent($"hid:{id}", name, Name, percent, isCurrent: true, isConnected: true);
            }
        }

        return Unavailable("Chuột không trả lời (có thể đang ngủ hoặc tắt)");

        BatteryReading Unavailable(string reason) =>
            BatteryReading.Unavailable($"hid:{id}", name, Name, isConnected: null, reason);
    }

    private static async Task<int?> QueryAsync(string path, byte transactionId, CancellationToken cancellationToken)
    {
        // Razer dùng feature report: gửi lệnh rồi phải tự hỏi lại tới khi chuột xử lý xong.
        using var channel = HidFeatureChannel.Open(path);
        if (channel is null || !channel.Send(RazerBatteryProtocol.CreateBatteryRequest(transactionId)))
        {
            return null;
        }

        for (var i = 0; i < MaxPolls; i++)
        {
            await Task.Delay(PollInterval, cancellationToken);
            if (channel.Receive(RazerBatteryProtocol.ReportLength) is { } reply
                && RazerBatteryProtocol.ParseBatteryReply(reply) is { } percent)
            {
                return percent;
            }
        }

        return null;
    }
}
