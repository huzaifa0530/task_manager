using WindowsSystemManager.Application.DTOs.Performance.Network;
namespace WindowsSystemManager.Application.Interfaces.Performance;

public interface INetworkPerformanceService
{
    WifiPerformanceDto GetWifiPerformance();
}