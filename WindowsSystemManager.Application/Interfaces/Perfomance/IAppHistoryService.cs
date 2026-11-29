
using WindowsSystemManager.Application.DTOs.Peromomance.AppHistory;

namespace WindowsSystemManager.Application.Interfaces.Perfomance;

public interface IAppHistoryService
{
    Task<IReadOnlyList<AppHistoryDto>> GetAppHistoryAsync(CancellationToken ct = default);
}