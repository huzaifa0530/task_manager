using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Memory;

public sealed class LinuxMemoryMonitor : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private readonly LinuxMemoryInfoReader _reader;
    private readonly LinuxMemoryMetricCache _cache;
    private readonly ILogger<LinuxMemoryMonitor> _logger;

    public LinuxMemoryMonitor(
        LinuxMemoryInfoReader reader,
        LinuxMemoryMetricCache cache,
        ILogger<LinuxMemoryMonitor> logger)
    {
        _reader = reader;
        _cache = cache;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        try
        {
            Sample();

            while (await timer.WaitForNextTickAsync(stoppingToken))
                Sample();
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Sample()
    {
        try
        {
            LinuxMemorySnapshot s = _reader.Read();
            long usedKb = Math.Max(0, s.TotalKb - s.AvailableKb);

            double percent = s.TotalKb > 0
                ? usedKb / (double)s.TotalKb * 100.0
                : 0;

            _cache.Add(percent, usedKb / 1024.0 / 1024.0);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to sample Linux memory.");
        }
    }
}