
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Cpu;

public sealed class SystemPerformanceCollector : BackgroundService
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
        using var timer = new PeriodicTimer(
            TimeSpan.FromSeconds(1));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    double cpuUsage = _cpuMonitor.GetCpuUsage();

                    if (double.IsFinite(cpuUsage) &&
                        cpuUsage >= 0)
                    {
                        _cpuHistoryCache.Add(cpuUsage);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "Unable to collect system CPU utilization.");
                }
            }
        }
        catch (OperationCanceledException) when (
            stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "System CPU performance collection stopped unexpectedly.");

            throw;
        }
    }
}
