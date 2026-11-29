namespace WindowsSystemManager.Application.DTOs.Peromomance;

public sealed class PerformanceHeaderDto
{
    public double CPUUtilization { get; set; }
    public double GPUUtilization { get; set; }
    public double MemoryUtilization { get; set; }
    public double DiskActiveTimePercent { get; set; }
    public double NetworkSendKbps { get; set; }
    public double NetworkReceiveKbps { get; set; }
    public double NetworkTotalKbps { get; set; }
}