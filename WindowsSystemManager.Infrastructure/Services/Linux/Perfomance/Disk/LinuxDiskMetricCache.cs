using WindowsSystemManager.Application.DTOs.Peromomance;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Disk;

public sealed record LinuxDiskMetric(
    double ActiveTimePercent,
    double AverageResponseTimeMs,
    double ReadSpeedKBps,
    double WriteSpeedKBps);

public sealed record LinuxDiskMetricSnapshot(
    LinuxDiskMetric Latest,
    List<DiskHistoryDto> ActiveTimeHistory,
    List<DiskHistoryDto> TransferRateHistory);

public sealed class LinuxDiskMetricCache
{
    public const int Capacity = 60;

    private readonly object _lock = new();
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public void Update(string disk, LinuxDiskMetric metric)
    {
        lock (_lock)
        {
            if (!_entries.TryGetValue(disk, out Entry? entry))
                _entries[disk] = entry = new Entry();

            DateTime now = DateTime.Now;

            entry.Latest = metric;

            entry.Active.Enqueue(new DiskHistoryDto
            {
                Timestamp = now,
                Value = metric.ActiveTimePercent
            });

            entry.Transfer.Enqueue(new DiskHistoryDto
            {
                Timestamp = now,
                Value = metric.ReadSpeedKBps + metric.WriteSpeedKBps
            });

            while (entry.Active.Count > Capacity) entry.Active.Dequeue();
            while (entry.Transfer.Count > Capacity) entry.Transfer.Dequeue();
        }
    }

    public void Remove(string disk)
    {
        lock (_lock)
            _entries.Remove(disk);
    }

    public LinuxDiskMetricSnapshot? Get(string disk)
    {
        lock (_lock)
        {
            return _entries.TryGetValue(disk, out Entry? e)
                ? new LinuxDiskMetricSnapshot(e.Latest, e.Active.ToList(), e.Transfer.ToList())
                : null;
        }
    }

    private sealed class Entry
    {
        public LinuxDiskMetric Latest { get; set; } = new(0, 0, 0, 0);
        public Queue<DiskHistoryDto> Active { get; } = new();
        public Queue<DiskHistoryDto> Transfer { get; } = new();
    }
}