using WindowsSystemManager.Application.DTOs.Performance.Memory;
namespace WindowsSystemManager.Application.Interfaces.Performance;

public interface IMemoryPerformanceService
{
    MemoryPerformanceDto GetMemoryPerformance();
}