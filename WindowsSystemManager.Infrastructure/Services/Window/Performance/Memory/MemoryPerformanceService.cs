using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;
namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Memory;

public sealed class MemoryPerformanceService : IMemoryPerformanceService
{
    private const double BytesPerGb = 1024d * 1024d * 1024d;
    private readonly MemoryMetricCache _cache;
    private readonly MemoryHardwareInfoService _hardware;
    public MemoryPerformanceService(MemoryMetricCache cache, MemoryHardwareInfoService hardware)
    {
        _cache = cache;
        _hardware = hardware;
    }
    public MemoryPerformanceDto GetMemoryPerformance()
    {
        var metric = _cache.GetCurrent();
        var hardware = _hardware.GetHardwareInfo();
        ulong reserved = hardware.InstalledMemoryBytes > metric.TotalMemoryBytes
            ? hardware.InstalledMemoryBytes - metric.TotalMemoryBytes
            : 0;
        return new MemoryPerformanceDto
        {
            TotalMemoryGB = metric.TotalMemoryBytes / BytesPerGb,
            UsedMemoryGB = metric.UsedMemoryBytes / BytesPerGb,
            AvailableMemoryGB = metric.AvailableMemoryBytes / BytesPerGb,
            UsagePercentage = metric.UsagePercentage,
            CommittedGB = metric.CommittedMemoryBytes / BytesPerGb,
            CommitLimitGB = metric.CommitLimitBytes / BytesPerGb,
            CachedGB = metric.CachedMemoryBytes / BytesPerGb,
            PagedPoolGB = metric.PagedPoolBytes / BytesPerGb,
            NonPagedPoolGB = metric.NonPagedPoolBytes / BytesPerGb,
            HardwareReservedGB = reserved / BytesPerGb,
            SpeedMHz = hardware.SpeedMHz,
            ConfiguredSpeedMHz = hardware.ConfiguredSpeedMHz,
            SlotsUsed = hardware.SlotsUsed,
            TotalSlots = hardware.TotalSlots,
            CompressedMemoryGB = metric.CompressedMemoryBytes / BytesPerGb,
            FormFactor = hardware.FormFactor,
            History = _cache.GetHistory().Select(x => new MemoryHistoryDto
            {
                Timestamp = x.Timestamp,
                UsagePercentage = x.UsagePercentage,
                UsedMemoryGB = x.UsedMemoryBytes / BytesPerGb
            }).ToList()
        };
    }
}