using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Network;

public sealed class LinuxNetworkPerformanceService : INetworkPerformanceService
{
    private readonly LinuxNetworkInterfaceSelector _selector;
    private readonly LinuxNetworkMonitor _monitor;
    private readonly LinuxNetworkAdapterInfoReader _adapter;
    private readonly LinuxWirelessInfoReader _wireless;

    public LinuxNetworkPerformanceService(
        LinuxNetworkInterfaceSelector selector,
        LinuxNetworkMonitor monitor,
        LinuxNetworkAdapterInfoReader adapter,
        LinuxWirelessInfoReader wireless)
    {
        _selector = selector;
        _monitor = monitor;
        _adapter = adapter;
        _wireless = wireless;
    }

    public WifiPerformanceDto GetWifiPerformance()
    {
        LinuxNetworkSelection selection = _selector.Select();
        LinuxThroughputSnapshot throughput = _monitor.GetCurrent();

        if (selection.ActiveInterface is null)
        {
            LinuxNetworkAdapterInfo? idle = selection.FallbackWirelessName is null
                ? null
                : _adapter.Get(selection.FallbackWirelessName);

            return new WifiPerformanceDto
            {
                AdapterName = idle?.Name ?? "Unavailable",
                AdapterModel = idle?.Model ?? "Unavailable",
                History = throughput.History
            };
        }

        LinuxNetworkAdapterInfo adapter = _adapter.Get(selection.ActiveInterface);
        LinuxWirelessInfo? wifi = selection.IsWireless
            ? _wireless.Get(selection.ActiveInterface)
            : null;

        return new WifiPerformanceDto
        {
            AdapterName = adapter.Name,
            AdapterModel = adapter.Model,
            SSID = wifi?.Ssid,
            ConnectionType = selection.IsWireless ? wifi?.ConnectionType : "Ethernet",
            IPv4 = adapter.IPv4,
            IPv6 = adapter.IPv6,
            SignalStrength = wifi?.SignalStrength,
            SendKbps = throughput.SendKbps,
            ReceiveKbps = throughput.ReceiveKbps,
            History = throughput.History
        };
    }
}