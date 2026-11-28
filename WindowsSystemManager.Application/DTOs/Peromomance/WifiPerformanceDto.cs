namespace WindowsSystemManager.Application.DTOs.Performance.Network;

public sealed class WifiPerformanceDto
{
    public string AdapterName { get; set; } = "Unavailable";
    public string AdapterModel { get; set; } = "Unavailable";
    public string? SSID { get; set; }
    public string? ConnectionType { get; set; }
    public string? IPv4 { get; set; }
    public string? IPv6 { get; set; }
    public int? SignalStrength { get; set; }
    public double SendKbps { get; set; }
    public double ReceiveKbps { get; set; }
    public List<WifiThroughputSampleDto> History { get; set; } = new();
}
public sealed class WifiThroughputSampleDto
{
    public DateTime Timestamp { get; set; }
    public double SendKbps { get; set; }
    public double ReceiveKbps { get; set; }
}