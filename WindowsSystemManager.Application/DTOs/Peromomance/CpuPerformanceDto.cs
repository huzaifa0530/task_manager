//namespace WindowsSystemManager.Application.DTOs.Performance.CPU;

//public sealed class CpuPerformanceDto
//{
//    public double CurrentUsage { get; set; }

//    public List<CpuHistoryDto> History { get; set; } = new();
//}

//public sealed class CpuHistoryDto
//{
//    public DateTime Timestamp { get; set; }

//    public double Usage { get; set; }
//}

namespace WindowsSystemManager.Application.DTOs.Peromomance;

public sealed class CpuPerformanceDto
{
    public double Utilization { get; set; }
    public string ProcessorName { get; set; } = "Unknown";
    public double SpeedGHz { get; set; }
    public double BaseSpeedGHz { get; set; }
    public int Sockets { get; set; }
    public int Cores { get; set; }
    public int LogicalProcessors { get; set; }
    public bool VirtualizationEnabled { get; set; }
    public long L1CacheKB { get; set; }
    public long L2CacheKB { get; set; }
    public long L3CacheKB { get; set; }
    public uint Processes { get; set; }
    public uint Threads { get; set; }
    public uint Handles { get; set; }
    public string Uptime { get; set; } = "0:00:00:00";
    public ulong UptimeSeconds { get; set; }
    public List<CpuHistoryDto> History { get; set; } = new();
}

public sealed class CpuHistoryDto
{
    public DateTime Timestamp { get; set; }

    public double Usage { get; set; }
}
