using WindowsSystemManager.Application.DTOs.Peromomance;
namespace WindowsSystemManager.Application.Interfaces.Perfomance;


public interface IGpuPerformanceService
{
    Task<GpuPerformanceDto> GetGpuPerformanceAsync();
}