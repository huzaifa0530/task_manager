using WindowsSystemManager.Application.DTOs.Peromomance;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Gpu;

public sealed record LinuxGpuMetric(
    double? Usage3D,
    double? UsageCopy,
    double? UsageVideoDecode,
    double? UsageVideoProcessing,
    long DedicatedMemoryUsed,
    long SharedMemoryUsed);

public sealed class LinuxGpuHistoryCache
{
    public const int Capacity = 300; 

    private readonly object _lock = new();
    private readonly Queue<GpuHistoryDto> _history = new();
    private LinuxGpuMetric _current = new(null, null, null, null, 0, 0);

    public void Update(LinuxGpuMetric metric)
    {
        lock (_lock)
        {
            _current = metric;

            _history.Enqueue(new GpuHistoryDto
            {
                Timestamp = DateTime.Now,
                Usage3D = metric.Usage3D,
                UsageCopy = metric.UsageCopy,
                UsageVideoDecode = metric.UsageVideoDecode,
                UsageVideoProcessing = metric.UsageVideoProcessing
            });

            while (_history.Count > Capacity)
                _history.Dequeue();
        }
    }

    public LinuxGpuMetric GetCurrent()
    {
        lock (_lock) return _current;
    }

    public List<GpuHistoryDto> GetHistory()
    {
        lock (_lock) return _history.ToList();
    }
}