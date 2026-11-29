
namespace WindowsSystemManager.Application.DTOs.Performance.Memory;

public sealed class MemoryPerformanceDto
{
    public double TotalMemoryGB { get; set; }
    public double UsedMemoryGB { get; set; }
    public double AvailableMemoryGB { get; set; }
    public double UsagePercentage { get; set; }
    public double CommittedGB { get; set; }
    public double CommitLimitGB { get; set; }
    public double CachedGB { get; set; }
    public double PagedPoolGB { get; set; }
    public double NonPagedPoolGB { get; set; }
    public double HardwareReservedGB { get; set; }
    public int SpeedMHz { get; set; }
    public int ConfiguredSpeedMHz { get; set; }
    public int SlotsUsed { get; set; }
    public int TotalSlots { get; set; }
    public string FormFactor { get; set; } = "Unknown";
    public double CompressedMemoryGB { get; set; }
    public List<MemoryHistoryDto> History { get; set; } = new();
}
public sealed class MemoryHistoryDto
{
    public DateTime Timestamp { get; set; }
    public double UsagePercentage { get; set; }
    public double UsedMemoryGB { get; set; }
}
