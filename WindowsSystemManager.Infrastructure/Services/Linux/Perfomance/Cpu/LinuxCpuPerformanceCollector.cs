using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Cpu;

public sealed class LinuxCpuPerformanceCollector : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private readonly LinuxSystemCpuMonitor _monitor;
    private readonly LinuxCpuHistoryCache _cache;
    private readonly ILogger<LinuxCpuPerformanceCollector> _logger;

    public LinuxCpuPerformanceCollector(
        LinuxSystemCpuMonitor monitor,
        LinuxCpuHistoryCache cache,
        ILogger<LinuxCpuPerformanceCollector> logger)
    {
        _monitor = monitor;
        _cache = cache;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _monitor.ReadUtilization(); 

        using var timer = new PeriodicTimer(Interval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    _cache.Add(_monitor.ReadUtilization());
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to sample Linux CPU utilization.");
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}