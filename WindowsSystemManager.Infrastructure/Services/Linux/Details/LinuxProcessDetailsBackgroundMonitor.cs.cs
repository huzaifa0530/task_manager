using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Detail;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Details;

public sealed class LinuxProcessDetailsBackgroundMonitor : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    private readonly LinuxProcessDetailsReader _reader;
    private readonly ProcessDetailsCache _cache;
    private readonly ILogger<LinuxProcessDetailsBackgroundMonitor> _logger;

    public LinuxProcessDetailsBackgroundMonitor(
        LinuxProcessDetailsReader reader,
        ProcessDetailsCache cache,
        ILogger<LinuxProcessDetailsBackgroundMonitor> logger)
    {
        _reader = reader;
        _cache = cache;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        using var timer = new PeriodicTimer(Interval);

        try
        {
            do
            {
                try
                {
                    _cache.Set(_reader.Read());
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Linux process details refresh failed.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }
    }
}