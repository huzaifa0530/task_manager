using WindowsSystemManager.Application.DTOs.Processes;

namespace WindowsSystemManager.Application.DTOs.User;

public sealed class UserPerformanceDto
{
    public string Username { get; set; } = "Unknown";
    public uint? SessionId { get; set; }
    public string SessionStatus { get; set; } = "Unknown";
    public int ProcessCount { get; set; }
    public double CPU { get; set; }
    public long MemoryUsageBytes { get; set; }
    public double MemoryUsageMB { get; set; }
    public double DiskReadMBps { get; set; }
    public double DiskWriteMBps { get; set; }
    public double DiskTotalMBps { get; set; }
    public double NetworkUploadBytesPerSecond { get; set; }
    public double NetworkDownloadBytesPerSecond { get; set; }
    public double NetworkMbps { get; set; }
    public double GPUUsagePercentage { get; set; }
    public List<string> GPUEngines { get; set; } = new();
    public List<ProcessDto> Processes { get; set; } = new();
}