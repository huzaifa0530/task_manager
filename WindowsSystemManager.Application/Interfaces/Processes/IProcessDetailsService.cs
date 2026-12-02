using WindowsSystemManager.Application.DTOs.Detail;

namespace WindowsSystemManager.Application.Interfaces.Processes
{
    public interface IProcessDetailsService
    {
        Task<List<ProcessDetailDto>> GetAllDetails(CancellationToken ct = default);
        Task<ProcessDetailDto?> GetDetailsByPid(int pid, CancellationToken ct = default);
    }
}