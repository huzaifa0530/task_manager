using WindowsSystemManager.Application.DTOs.Peromomance;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Cpu;

public sealed class LinuxCpuHistoryCache
{

    public const int Capacity = 60;

    private readonly object _lock = new();
    private readonly Queue<CpuHistoryDto> _history = new();
    private double _latest;

    public void Add(double usage)
    {
        lock (_lock)
        {
            _latest = usage;
            _history.Enqueue(new CpuHistoryDto
            {
                Timestamp = DateTime.Now,
                Usage = usage
            });

            while (_history.Count > Capacity)
                _history.Dequeue();
        }
    }

    public double Latest
    {
        get { lock (_lock) return _latest; }
    }

    public List<CpuHistoryDto> GetSnapshot()
    {
        lock (_lock)
            return _history.ToList();
    }
}