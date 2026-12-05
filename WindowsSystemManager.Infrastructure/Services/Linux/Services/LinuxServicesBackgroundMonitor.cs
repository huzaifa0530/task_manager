using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WindowsSystemManager.Infrastructure.Services.Window.WindowsServices;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Services;

public sealed class LinuxServicesBackgroundMonitor : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    private readonly LinuxServiceReader _reader;
    private readonly ServicesCache _cache;
    private readonly ILogger<LinuxServicesBackgroundMonitor> _logger;

    public LinuxServicesBackgroundMonitor(
        LinuxServiceReader reader,
        ServicesCache cache,
        ILogger<LinuxServicesBackgroundMonitor> logger)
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
                    _cache.Set(await _reader.ReadAsync(stoppingToken));
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Linux services refresh failed.");
                    _cache.Set(new()); 
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }
    }
}