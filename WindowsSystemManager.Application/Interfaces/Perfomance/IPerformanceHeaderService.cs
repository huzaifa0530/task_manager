using WindowsSystemManager.Application.DTOs.Peromomance;
namespace WindowsSystemManager.Application.Interfaces.Performance;

public interface IPerformanceHeaderService
{
    Task<PerformanceHeaderDto> GetPerformanceHeaderAsync();
}