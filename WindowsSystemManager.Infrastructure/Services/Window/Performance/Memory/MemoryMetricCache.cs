
using System.Collections.Concurrent;
namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Memory;

public sealed class MemoryMetricCache
{
    private readonly ConcurrentQueue<MemoryHistorySample> _history = new();
    private readonly object _lock = new();
    private MemoryMetric _current = new();
    public void Update(MemoryMetric metric)
    {
        lock (_lock)
            _current = metric;
        _history.Enqueue(new MemoryHistorySample
        {
            Timestamp = DateTime.UtcNow,
            UsagePercentage = metric.UsagePercentage,
            UsedMemoryBytes = metric.UsedMemoryBytes
        });
        while (_history.Count > 60)
            _history.TryDequeue(out _);
    }
    public MemoryMetric GetCurrent()
    {
        lock (_lock)
            return _current;
    }
    public List<MemoryHistorySample> GetHistory()
    {
        return _history.ToList();
    }
}
public sealed class MemoryMetric
{
    public ulong TotalMemoryBytes { get; set; }
    public ulong UsedMemoryBytes { get; set; }
    public ulong AvailableMemoryBytes { get; set; }
    public double UsagePercentage { get; set; }
    public ulong CommittedMemoryBytes { get; set; }
    public ulong CommitLimitBytes { get; set; }
    public ulong CachedMemoryBytes { get; set; }
    public ulong PagedPoolBytes { get; set; }
    public ulong NonPagedPoolBytes { get; set; }
    public ulong CompressedMemoryBytes { get; set; }
}
public sealed class MemoryHistorySample
{
    public DateTime Timestamp { get; set; }
    public double UsagePercentage { get; set; }
    public ulong UsedMemoryBytes { get; set; }
}
