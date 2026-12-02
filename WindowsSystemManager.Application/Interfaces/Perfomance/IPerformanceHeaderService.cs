using WindowsSystemManager.Application.DTOs.Peromomance;
namespace WindowsSystemManager.Application.Interfaces.Perfomance;


public interface IPerformanceHeaderService
{
    Task<PerformanceHeaderDto> GetPerformanceHeaderAsync();
}