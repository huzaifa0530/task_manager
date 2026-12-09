
using System.Collections.Generic;

namespace WindowsSystemManager.Application.DTOs.Processes;

public class GroupedProcessDto
{
    public string ApplicationName { get; set; } = string.Empty;
    public string ExecutablePath { get; set; } = string.Empty;
    public int ProcessCount { get; set; }
    public long TotalMemoryUsage { get; set; }
    public double TotalCpu { get; set; } = -1;
    public double TotalDiskReadMBps { get; set; } = -1;
    public double TotalDiskWriteMBps { get; set; } = -1;
    public double TotalNetworkUploadBytesPerSecond { get; set; } = -1;
    public double TotalNetworkDownloadBytesPerSecond { get; set; } = -1;
    public double TotalGpuUsagePercentage { get; set; } = -1;
    public List<ProcessDto> Processes { get; set; } = new();
}
