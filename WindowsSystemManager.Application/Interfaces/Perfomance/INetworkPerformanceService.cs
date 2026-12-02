using WindowsSystemManager.Application.DTOs.Peromomance;

namespace WindowsSystemManager.Application.Interfaces.Perfomance;


public interface INetworkPerformanceService
{
    WifiPerformanceDto GetWifiPerformance();
}