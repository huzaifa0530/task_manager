// Project: WindowsSystemManager.Infrastructure
// Path:    Services/Performance/AppHistory/AppHistoryBackgroundMonitor.cs  (new file)
// Contains the cache + the background refresher (same pattern as your other monitors).
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WindowsSystemManager.Application.DTOs.Peromomance.AppHistory;

namespace WindowsSystemManager.Infrastructure.Services.Performance.AppHistory;

public sealed class AppHistoryCache
{
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile IReadOnlyList<AppHistoryDto> _items = Array.Empty<AppHistoryDto>();

    public DateTime? UpdatedUtc { get; private set; }

    public void Set(IReadOnlyList<AppHistoryDto> items)
    {
        _items = items;
        UpdatedUtc = DateTime.UtcNow;
        _ready.TrySetResult();
    }

    public IReadOnlyList<AppHistoryDto> Get() => _items;

    /// <summary>Completes after the first successful load.</summary>
    public Task WaitUntilReadyAsync(CancellationToken ct) => _ready.Task.WaitAsync(ct);
}

public sealed class AppHistoryBackgroundMonitor : BackgroundService
{
    private const int Days = 30; // Task Manager shows roughly the last 30 days
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

    private readonly SrumReader _reader;
    private readonly AppHistoryCache _cache;
    private readonly ILogger<AppHistoryBackgroundMonitor> _logger;

    public AppHistoryBackgroundMonitor(
        SrumReader reader, AppHistoryCache cache, ILogger<AppHistoryBackgroundMonitor> logger)
    {
        _reader = reader;
        _cache = cache;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Yield so app startup is not blocked by the first (slow) load.
        await Task.Yield();

        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                var items = await Task.Run(() => Refresh(stoppingToken), stoppingToken);
                _cache.Set(items);
                _logger.LogInformation("App history refreshed: {Count} apps.", items.Count);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "App history refresh failed (is the API running as Administrator?).");
            }
        }
        while (await WaitNextAsync(timer, stoppingToken));
    }

    private IReadOnlyList<AppHistoryDto> Refresh(CancellationToken ct)
    {
        var to = DateTime.UtcNow;
        var from = to.AddDays(-Days);

        return _reader.Read(from, to, ct)
            .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Select(r => new AppHistoryDto
            {
                Name = r.Name,
                CpuTime = FormatCpu(r.CpuSeconds),
                CpuTimeSeconds = r.CpuSeconds,
                Network = FormatMb(r.NetworkBytes),
                NetworkBytes = r.NetworkBytes,
                MeteredNetwork = FormatMb(r.MeteredBytes),
                MeteredNetworkBytes = r.MeteredBytes,
                TileUpdates = FormatMb(r.TileBytes),
                TileUpdateBytes = r.TileBytes
            })
            .ToList();
    }

    private static async Task<bool> WaitNextAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try { return await timer.WaitForNextTickAsync(ct); }
        catch (OperationCanceledException) { return false; }
    }

    private static string FormatCpu(double seconds)
    {
        var t = TimeSpan.FromSeconds(seconds);
        return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
    }

    private static string FormatMb(long bytes) => $"{bytes / 1024d / 1024d:0.0} MB";
}