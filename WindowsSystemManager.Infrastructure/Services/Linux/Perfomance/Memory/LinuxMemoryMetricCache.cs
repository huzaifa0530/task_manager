using WindowsSystemManager.Application.DTOs.Peromomance;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Memory;

public sealed class LinuxMemoryMetricCache
{
    public const int Capacity = 60;

    private readonly object _lock = new();
    private readonly Queue<MemoryHistoryDto> _history = new();

    public void Add(double usagePercentage, double usedMemoryGB)
    {
        lock (_lock)
        {
            _history.Enqueue(new MemoryHistoryDto
            {
                Timestamp = DateTime.Now,
                UsagePercentage = usagePercentage,
                UsedMemoryGB = usedMemoryGB
            });

            while (_history.Count > Capacity)
                _history.Dequeue();
        }
    }

    public List<MemoryHistoryDto> GetSnapshot()
    {
        lock (_lock)
            return _history.ToList();
    }
}