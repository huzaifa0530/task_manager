using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Netwrok;

public sealed class NetworkPerformanceService : INetworkPerformanceService
{
    private readonly WifiMonitor _wifiMonitor;
    public NetworkPerformanceService(WifiMonitor wifiMonitor)
    {
        _wifiMonitor = wifiMonitor;
    }
    public WifiPerformanceDto GetWifiPerformance()
    {
        var snapshot = _wifiMonitor.GetCurrent();
        return new WifiPerformanceDto
        {
            AdapterName = snapshot.AdapterName,
            AdapterModel = snapshot.AdapterModel,
            SSID = snapshot.SSID,
            ConnectionType = snapshot.ConnectionType,
            IPv4 = snapshot.IPv4,
            IPv6 = snapshot.IPv6,
            SignalStrength = snapshot.SignalStrength,
            SendKbps = snapshot.SendKbps,
            ReceiveKbps = snapshot.ReceiveKbps,
            History = snapshot.History.Select(x => new WifiThroughputSampleDto
            {
                Timestamp = x.Timestamp,
                SendKbps = x.SendKbps,
                ReceiveKbps = x.ReceiveKbps
            }).ToList()
        };
    }
}