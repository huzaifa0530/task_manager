
using WindowsSystemManager.Application.DTOs.Peromomance.AppHistory;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.AppHistory;

public sealed class AppHistoryService : IAppHistoryService
{
    private readonly AppHistoryCache _cache;

    public AppHistoryService(AppHistoryCache cache)
    {
        _cache = cache;
    }

    public async Task<IReadOnlyList<AppHistoryDto>> GetAppHistoryAsync(
        CancellationToken ct = default)
    {
        await _cache.WaitUntilReadyAsync(ct);
        ct.ThrowIfCancellationRequested();

        return _cache.Get();
    }
}
