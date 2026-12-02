using WindowsSystemManager.Application.DTOs.Peromomance;

namespace WindowsSystemManager.Application.Interfaces.Perfomance;


public interface IDiskPerformanceService
{
    List<DiskPerformanceDto> GetDiskPerformance();
}
