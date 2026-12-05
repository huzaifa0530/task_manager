using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;
namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Cpu;

public sealed class SystemCpuPerformanceService : ISystemCpuPerformanceService
{
    private readonly CpuHistoryCache _cpuHistoryCache;
    private readonly CpuHardwareInfoService _cpuHardwareInfoService;
    private readonly CpuSystemStatisticsService _cpuSystemStatisticsService;
    public SystemCpuPerformanceService(
        CpuHistoryCache cpuHistoryCache,
        CpuHardwareInfoService cpuHardwareInfoService,
        CpuSystemStatisticsService cpuSystemStatisticsService)
    {
        _cpuHistoryCache = cpuHistoryCache;
        _cpuHardwareInfoService = cpuHardwareInfoService;
        _cpuSystemStatisticsService = cpuSystemStatisticsService;
    }
    public Task<CpuPerformanceDto> GetCpuPerformanceAsync()
    {
        var history = _cpuHistoryCache.GetHistory();
        double currentUsage = history.LastOrDefault()?.Usage ?? 0;
        var historyDtos = history.Select(entry => new CpuHistoryDto
        {
            Timestamp = entry.Timestamp,
            Usage = entry.Usage
        }).ToList();

      var hardware = _cpuHardwareInfoService.GetCpuHardwareInfo();
      var statistics = _cpuSystemStatisticsService.GetSystemStatistics();

        var dto = new CpuPerformanceDto
        {
            Utilization = currentUsage,
            History = historyDtos,
            ProcessorName = hardware.ProcessorName,
            SpeedGHz = hardware.CurrentSpeedGHz,
            BaseSpeedGHz = hardware.BaseSpeedGHz,
            Sockets = hardware.Sockets,
            Cores = hardware.Cores,
            LogicalProcessors = hardware.LogicalProcessors,
            VirtualizationEnabled = hardware.VirtualizationEnabled,
            L1CacheKB = hardware.L1CacheKB,
            L2CacheKB = hardware.L2CacheKB,
            L3CacheKB = hardware.L3CacheKB,
            Processes = statistics.Processes,
            Threads = statistics.Threads,
            Handles = statistics.Handles,
            Uptime = statistics.Uptime,
            UptimeSeconds = statistics.UptimeSeconds
        };
return Task.FromResult(dto);
    }
}
