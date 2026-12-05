
using System.Collections.Concurrent;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Disk;

public sealed class DiskMetricCache
{
    private readonly ConcurrentDictionary<int, DiskMetric> _current = new();
    private readonly ConcurrentDictionary<int, ConcurrentQueue<DiskHistorySample>> _history = new();

    public void Update(int diskNumber, DiskMetric metric)
    {
        _current[diskNumber] = metric;
        var queue = _history.GetOrAdd(diskNumber, _ => new ConcurrentQueue<DiskHistorySample>());
        queue.Enqueue(new DiskHistorySample
        {
            Timestamp = DateTime.UtcNow,
            ActiveTimePercent = metric.ActiveTimePercent,
            TransferRateKBps = metric.ReadSpeedKBps + metric.WriteSpeedKBps
        });
        while (queue.Count > 60)
            queue.TryDequeue(out _);
    }

    public DiskMetric GetCurrent(int diskNumber)
    {
        return _current.TryGetValue(diskNumber, out var metric) ? metric : new DiskMetric();
    }

    public List<DiskHistorySample> GetHistory(int diskNumber)
    {
        return _history.TryGetValue(diskNumber, out var queue) ? queue.ToList() : new List<DiskHistorySample>();
    }
}

public sealed class DiskMetric
{
    public double ActiveTimePercent { get; set; }
    public double AverageResponseTimeMs { get; set; }
    public double ReadSpeedKBps { get; set; }
    public double WriteSpeedKBps { get; set; }
}

public sealed class DiskHistorySample
{
    public DateTime Timestamp { get; set; }
    public double ActiveTimePercent { get; set; }
    public double TransferRateKBps { get; set; }
}
