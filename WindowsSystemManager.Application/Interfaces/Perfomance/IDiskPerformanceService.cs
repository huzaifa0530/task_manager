
using WindowsSystemManager.Application.DTOs.Performance.Disk;

namespace WindowsSystemManager.Application.Interfaces.Performance;

public interface IDiskPerformanceService
{
    List<DiskPerformanceDto> GetDiskPerformance();
}
