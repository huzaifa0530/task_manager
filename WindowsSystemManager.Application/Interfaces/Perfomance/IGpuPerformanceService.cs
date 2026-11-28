using WindowsSystemManager.Application.DTOs.Performance.GPU;
using WindowsSystemManager.Application.DTOs.Peromomance;

namespace WindowsSystemManager.Application.Interfaces.Performance;

public interface IGpuPerformanceService
{
    Task<GpuPerformanceDto> GetGpuPerformanceAsync();
}