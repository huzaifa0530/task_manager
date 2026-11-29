
namespace WindowsSystemManager.Application.DTOs.Peromomance.AppHistory;
public sealed class AppHistoryDto
{
    public string Name { get; set; } = "";
    public string CpuTime { get; set; } = "0:00:00";
    public double CpuTimeSeconds { get; set; }
    public string Network { get; set; } = "0.0 MB";
    public long NetworkBytes { get; set; }
    public string MeteredNetwork { get; set; } = "0.0 MB";
    public long MeteredNetworkBytes { get; set; }
    public string TileUpdates { get; set; } = "0.0 MB";
    public long TileUpdateBytes { get; set; }
}