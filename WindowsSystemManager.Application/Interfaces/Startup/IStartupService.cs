using WindowsSystemManager.Application.DTOs.Startup;
namespace WindowsSystemManager.Application.Interfaces.Startup
{
    public interface IStartupService
    {
        Task<List<StartupItemDto>> GetStartupItems(CancellationToken ct = default);
        Task SetStartupEnabledAsync(string id, string startupType, string location,
                            bool enabled, CancellationToken ct = default);
    }
}