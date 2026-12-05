using WindowsSystemManager.Application.DTOs.Detail;
using WindowsSystemManager.Application.Interfaces.Processes;
using WindowsSystemManager.Application.Interfaces.Processes;

namespace WindowsSystemManager.Infrastructure.Services.Window.Processes.Detail;

public sealed class ProcessDetailsService : IProcessDetailsService
{
    private readonly ProcessDetailsCache _cache;

    public ProcessDetailsService(ProcessDetailsCache cache) => _cache = cache;

    public async Task<List<ProcessDetailDto>> GetAllDetails(CancellationToken ct = default)
    {
        await _cache.WaitUntilReadyAsync(ct);
        return _cache.Get();
    }

    public async Task<ProcessDetailDto?> GetDetailsByPid(int pid, CancellationToken ct = default)
    {
        await _cache.WaitUntilReadyAsync(ct);
        return _cache.Get().FirstOrDefault(p => p.ProcessId == pid);
    }
}