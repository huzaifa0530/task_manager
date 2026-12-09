
using System.Collections.Concurrent;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Cpu;

public sealed class CpuHistoryCache
{
    private readonly ConcurrentQueue<CpuHistoryEntry> _history = new();

    private readonly TimeSpan _historyDuration =
        TimeSpan.FromMinutes(5);

    public void Add(double cpuUsage)
    {
        if (!double.IsFinite(cpuUsage) ||
            cpuUsage < 0 ||
            cpuUsage > 100)
        {
            return;
        }

        var entry = new CpuHistoryEntry
        {
            Timestamp = DateTime.UtcNow,
            Usage = cpuUsage
        };

        _history.Enqueue(entry);

        RemoveExpiredEntries();
    }

    public List<CpuHistoryEntry> GetHistory()
    {
        RemoveExpiredEntries();

        return _history.ToList();
    }

    private void RemoveExpiredEntries()
    {
        DateTime cutoff = DateTime.UtcNow - _historyDuration;

        while (_history.TryPeek(out var oldest) &&
               oldest.Timestamp < cutoff)
        {
            _history.TryDequeue(out _);
        }
    }
}

public sealed class CpuHistoryEntry
{
    public DateTime Timestamp { get; set; }

    public double Usage { get; set; }
}
