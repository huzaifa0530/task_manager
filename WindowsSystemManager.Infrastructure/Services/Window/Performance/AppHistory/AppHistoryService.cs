// Project: WindowsSystemManager.Infrastructure
// Path:    Services/Performance/AppHistory/AppHistoryService.cs  (replace)
using WindowsSystemManager.Application.DTOs.Peromomance.AppHistory;
using WindowsSystemManager.Application.Interfaces.Perfomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.AppHistory;

public sealed class AppHistoryService : IAppHistoryService
{
    private readonly AppHistoryCache _cache;

    public AppHistoryService(AppHistoryCache cache) => _cache = cache;

    public async Task<IReadOnlyList<AppHistoryDto>> GetAppHistoryAsync(CancellationToken ct = default)
    {
        // Only the very first request after startup waits; later requests return instantly from the cache.
        await _cache.WaitUntilReadyAsync(ct);
        return _cache.Get();
    }
}