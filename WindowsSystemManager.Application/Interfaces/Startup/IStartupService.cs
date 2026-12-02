using WindowsSystemManager.Application.DTOs.Startup;
namespace WindowsSystemManager.Application.Interfaces.Startup
{
    public interface IStartupService
    {
        Task<List<StartupItemDto>> GetStartupItems(CancellationToken ct = default);
    }
}