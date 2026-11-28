namespace WindowsSystemManager.Application.DTOs.Performance.GPU;

public sealed class GpuPerformanceDto
{
    public string Name { get; set; } = "Unknown";
    public string DriverVersion { get; set; } = "Unknown";
    public string DriverDate { get; set; } = "Unknown";
    public string DirectXVersion { get; set; } = "Unavailable";
    public string FeatureLevel { get; set; } = "Unavailable";
    public string PhysicalLocation { get; set; } = "Unavailable";
    public double? Usage3D { get; set; }
    public double? UsageCopy { get; set; }
    public double? UsageVideoDecode { get; set; }
    public double? UsageVideoProcessing { get; set; }
    public long DedicatedMemoryUsed { get; set; }
    public long SharedMemoryUsed { get; set; }
    public long? DedicatedMemoryTotal { get; set; }
    public long? SharedMemoryTotal { get; set; }
    public long TotalMemoryUsed => DedicatedMemoryUsed + SharedMemoryUsed;
    public long? TotalMemory => DedicatedMemoryTotal.HasValue && SharedMemoryTotal.HasValue ? DedicatedMemoryTotal.Value + SharedMemoryTotal.Value : null;
    public List<GpuHistoryDto> History { get; set; } = new();
}
public sealed class GpuHistoryDto
{
    public DateTime Timestamp { get; set; }
    public double? Usage3D { get; set; }
    public double? UsageCopy { get; set; }
    public double? UsageVideoDecode { get; set; }
    public double? UsageVideoProcessing { get; set; }
}