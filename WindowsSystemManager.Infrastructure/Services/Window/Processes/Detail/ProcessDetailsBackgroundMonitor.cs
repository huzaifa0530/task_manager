using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WindowsSystemManager.Application.DTOs.Detail;

namespace WindowsSystemManager.Infrastructure.Services.Window.Processes.Detail;

public sealed class ProcessDetailsCache
{
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile List<ProcessDetailDto> _items = new();

    public void Set(List<ProcessDetailDto> items)
    {
        _items = items;
        _ready.TrySetResult();
    }

    public List<ProcessDetailDto> Get() => _items;

    public Task WaitUntilReadyAsync(CancellationToken ct) => _ready.Task.WaitAsync(ct);
}

public sealed class ProcessDetailsBackgroundMonitor : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    private readonly ProcessDetailsReader _reader;
    private readonly ProcessDetailsCache _cache;
    private readonly ILogger<ProcessDetailsBackgroundMonitor> _logger;

    public ProcessDetailsBackgroundMonitor(
        ProcessDetailsReader reader, ProcessDetailsCache cache, ILogger<ProcessDetailsBackgroundMonitor> logger)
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
                _logger.LogError(ex, "Process details refresh failed.");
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