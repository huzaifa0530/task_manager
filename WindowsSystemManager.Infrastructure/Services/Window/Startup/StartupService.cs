using WindowsSystemManager.Application.DTOs.Startup;
using WindowsSystemManager.Application.Interfaces.Startup;
using WindowsSystemManager.Application.Interfaces.Startup;

namespace WindowsSystemManager.Infrastructure.Services.Window.Startup;

public sealed class StartupService : IStartupService
{
    private static readonly TimeSpan CacheTime = TimeSpan.FromSeconds(30);

    private readonly StartupReader _reader;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private List<StartupItemDto>? _cache;
    private DateTime _cachedAtUtc;

    public StartupService(StartupReader reader) => _reader = reader;

    public async Task<List<StartupItemDto>> GetStartupItems(CancellationToken ct = default)
    {
        if (IsFresh()) return _cache!;

        await _lock.WaitAsync(ct);
        try
        {
            if (IsFresh()) return _cache!;

            _cache = await Task.Run(() => _reader.Read(), ct);
            _cachedAtUtc = DateTime.UtcNow;
            return _cache;
        }
        finally
        {
            _lock.Release();
        }
    }

    private bool IsFresh() => _cache is not null && DateTime.UtcNow - _cachedAtUtc < CacheTime;
}