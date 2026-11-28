using WindowsSystemManager.Application.DTOs.Peromomance;

namespace WindowsSystemManager.Application.Interfaces.Performance;

public interface ISystemCpuPerformanceService
{
    Task<CpuPerformanceDto> GetCpuPerformanceAsync();
}
