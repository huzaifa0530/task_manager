
using WindowsSystemManager.Application.DTOs.Services;

namespace WindowsSystemManager.Application.Interfaces.Services
{
    public interface IServiceInfoService
    {
        Task<List<ServiceDto>> GetAllServices(CancellationToken ct = default);
        Task<ServiceDto?> GetServiceByName(string name, CancellationToken ct = default);
    }
}