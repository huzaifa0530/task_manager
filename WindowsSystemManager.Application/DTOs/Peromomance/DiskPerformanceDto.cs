
namespace WindowsSystemManager.Application.DTOs.Performance.Disk;

public sealed class DiskPerformanceDto
{
    public int DiskNumber { get; set; }
    public string Name { get; set; } = "Unknown";
    public string Model { get; set; } = "Unknown";
    public List<string> DriveLetters { get; set; } = new();
    public string Type { get; set; } = "Unknown";
    public double ActiveTimePercent { get; set; }
    public double AverageResponseTimeMs { get; set; }
    public double CapacityGB { get; set; }
    public double FormattedGB { get; set; }
    public bool IsSystemDisk { get; set; }
    public bool HasPageFile { get; set; }
    public double ReadSpeedKBps { get; set; }
    public double WriteSpeedKBps { get; set; }
    public List<DiskHistoryDto> ActiveTimeHistory { get; set; } = new();
    public List<DiskHistoryDto> TransferRateHistory { get; set; } = new();
}

public sealed class DiskHistoryDto
{
    public DateTime Timestamp { get; set; }
    public double Value { get; set; }
}
