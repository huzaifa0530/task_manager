
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WindowsSystemManager.Infrastructure.Services.Performance.CPU;

namespace WindowsSystemManager.Infrastructure.Services.Performance;

public  class SystemPerformanceCollector : BackgroundService
{
    private readonly SystemCpuMonitor _cpuMonitor;
    private readonly CpuHistoryCache _cpuHistoryCache;
    private readonly ILogger<SystemPerformanceCollector> _logger;

    public SystemPerformanceCollector(
        SystemCpuMonitor cpuMonitor,
        CpuHistoryCache cpuHistoryCache,
        ILogger<SystemPerformanceCollector> logger)
    {
        _cpuMonitor = cpuMonitor;
        _cpuHistoryCache = cpuHistoryCache;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                double cpuUsage = _cpuMonitor.GetCpuUsage();

                _cpuHistoryCache.Add(cpuUsage);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "collection failed.");
        }
    }
}
