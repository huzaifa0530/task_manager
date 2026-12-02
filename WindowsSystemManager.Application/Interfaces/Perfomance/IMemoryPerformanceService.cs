using WindowsSystemManager.Application.DTOs.Peromomance;
namespace WindowsSystemManager.Application.Interfaces.Perfomance;


public interface IMemoryPerformanceService
{
    MemoryPerformanceDto GetMemoryPerformance();
}