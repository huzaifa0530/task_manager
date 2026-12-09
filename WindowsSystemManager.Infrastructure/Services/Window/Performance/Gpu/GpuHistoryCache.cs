
using System.Collections.Concurrent;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Gpu;

public sealed class GpuHistoryCache
{
    private readonly ConcurrentQueue<GpuHistorySample> _history = new();
    private readonly object _lock = new();

    private GpuMetric _current = new();

    public void Update(GpuMetric metric)
    {
        lock (_lock)
        {
            _current = metric;

            _history.Enqueue(new GpuHistorySample
            {
                Timestamp = DateTime.UtcNow,
                Usage3D = metric.Usage3D,
                UsageCopy = metric.UsageCopy,
                UsageVideoDecode = metric.UsageVideoDecode,
                UsageVideoProcessing = metric.UsageVideoProcessing
            });

            while (_history.Count > 300)
                _history.TryDequeue(out _);
        }
    }

    public GpuMetric GetCurrent()
    {
        lock (_lock)
            return _current;
    }

    public List<GpuHistorySample> GetHistory()
    {
        lock (_lock)
            return _history.ToList();
    }
}

public sealed class GpuMetric
{
    public double? Usage3D { get; set; }
    public double? UsageCopy { get; set; }
    public double? UsageVideoDecode { get; set; }
    public double? UsageVideoProcessing { get; set; }
    public long DedicatedMemoryUsed { get; set; }
    public long SharedMemoryUsed { get; set; }
}

public sealed class GpuHistorySample
{
    public DateTime Timestamp { get; set; }
    public double? Usage3D { get; set; }
    public double? UsageCopy { get; set; }
    public double? UsageVideoDecode { get; set; }
    public double? UsageVideoProcessing { get; set; }
}
