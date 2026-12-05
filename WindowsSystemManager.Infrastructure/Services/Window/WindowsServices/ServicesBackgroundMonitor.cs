// Project: WindowsSystemManager.Infrastructure
// Path:    Services/WindowsServices/ServicesBackgroundMonitor.cs  (new file)
// Cache + background refresher, same pattern as your other monitors.
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WindowsSystemManager.Application.DTOs.Services;

namespace WindowsSystemManager.Infrastructure.Services.Window.WindowsServices;

public sealed class ServicesCache
{
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile List<ServiceDto> _items = new();

    public void Set(List<ServiceDto> items)
    {
        _items = items;
        _ready.TrySetResult();
    }

    public List<ServiceDto> Get() => _items;

    public Task WaitUntilReadyAsync(CancellationToken ct) => _ready.Task.WaitAsync(ct);
}

public sealed class ServicesBackgroundMonitor : BackgroundService
{
    // Service status changes often (start/stop), so refresh every few seconds.
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    private readonly WindowsServiceReader _reader;
    private readonly ServicesCache _cache;
    private readonly ILogger<ServicesBackgroundMonitor> _logger;

    public ServicesBackgroundMonitor(
        WindowsServiceReader reader, ServicesCache cache, ILogger<ServicesBackgroundMonitor> logger)
    {
        _reader = reader;
        _cache = cache;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                var items = await Task.Run(() => _reader.Read(), stoppingToken);
                _cache.Set(items);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Services refresh failed.");
            }
        }
        while (await WaitNextAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitNextAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try { return await timer.WaitForNextTickAsync(ct); }
        catch (OperationCanceledException) { return false; }
    }
}