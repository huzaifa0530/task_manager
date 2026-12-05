// Project: WindowsSystemManager.Infrastructure
// Path:    Services/WindowsServices/ServiceInfoService.cs  (new file)
using WindowsSystemManager.Application.DTOs.Services;
using WindowsSystemManager.Application.Interfaces.Services;
using WindowsSystemManager.Application.Interfaces.Services;

namespace WindowsSystemManager.Infrastructure.Services.Window.WindowsServices;

public sealed class ServiceInfoService : IServiceInfoService
{
    private readonly ServicesCache _cache;

    public ServiceInfoService(ServicesCache cache) => _cache = cache;

    public async Task<List<ServiceDto>> GetAllServices(CancellationToken ct = default)
    {
        await _cache.WaitUntilReadyAsync(ct);
        return _cache.Get();
    }

    public async Task<ServiceDto?> GetServiceByName(string name, CancellationToken ct = default)
    {
        await _cache.WaitUntilReadyAsync(ct);
        return _cache.Get().FirstOrDefault(s =>
            string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
    }
}