
namespace WindowsSystemManager.Application.DTOs.Detail;

public sealed class ProcessDetailDto
{
    public string Name { get; set; } = "";

    public int ProcessId { get; set; }

    public string Status { get; set; } = "Running";

    public string UserName { get; set; } = "";

    public string CpuPercent { get; set; } = "00";

    public string MemoryKB { get; set; } = "0 K";

    public string UacVirtualization { get; set; } = "";
}