namespace TaskbarMonitor.Core.Battery;

/// <summary>Quyết định khi nào cần báo pin yếu. Mỗi lần tụt dưới ngưỡng chỉ báo một lần.</summary>
public sealed class LowBatteryDetector
{
    // Phải sạc vượt ngưỡng thêm 5% mới báo lại, để pin dao động 19-20% không gây báo liên tục.
    private const int RearmMargin = 5;

    private readonly HashSet<string> _alerted = [];

    /// <summary>Trả về các thiết bị vừa tụt xuống dưới ngưỡng. Bỏ qua số cũ và thiết bị đang sạc.</summary>
    public IReadOnlyList<BatteryReading> Check(IEnumerable<BatteryReading> readings, int threshold)
    {
        var alerts = new List<BatteryReading>();
        foreach (var reading in readings.Where(r => r.Status == BatteryStatus.Current))
        {
            if (reading.Percent < threshold && !reading.IsCharging)
            {
                if (_alerted.Add(reading.DeviceKey))
                {
                    alerts.Add(reading);
                }
            }
            else if (reading.Percent >= threshold + RearmMargin)
            {
                _alerted.Remove(reading.DeviceKey);
            }
        }

        return alerts;
    }
}
