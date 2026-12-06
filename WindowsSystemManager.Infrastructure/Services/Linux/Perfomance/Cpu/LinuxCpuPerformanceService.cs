using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Cpu;

public sealed class LinuxCpuPerformanceService : ISystemCpuPerformanceService
{
    private readonly LinuxCpuHistoryCache _cache;
    private readonly LinuxCpuHardwareInfoService _hardware;
    private readonly LinuxCpuSystemStatisticsService _statistics;

    public LinuxCpuPerformanceService(
        LinuxCpuHistoryCache cache,
        LinuxCpuHardwareInfoService hardware,
        LinuxCpuSystemStatisticsService statistics)
    {
        _cache = cache;
        _hardware = hardware;
        _statistics = statistics;
    }

    public Task<CpuPerformanceDto> GetCpuPerformanceAsync()
    {
        LinuxCpuHardwareInfo info = _hardware.GetInfo();
        ulong uptime = _statistics.GetUptimeSeconds();

        var dto = new CpuPerformanceDto
        {
            Utilization = _cache.Latest,
            ProcessorName = info.ProcessorName,
            SpeedGHz = _hardware.GetCurrentSpeedGHz(),
            BaseSpeedGHz = info.BaseSpeedGHz,
            Sockets = info.Sockets,
            Cores = info.Cores,
            LogicalProcessors = info.LogicalProcessors,
            VirtualizationEnabled = info.VirtualizationEnabled,
            L1CacheKB = info.L1CacheKB,
            L2CacheKB = info.L2CacheKB,
            L3CacheKB = info.L3CacheKB,
            Processes = _statistics.GetProcessCount(),
            Threads = _statistics.GetThreadCount(),
            Handles = _statistics.GetHandleCount(),
            UptimeSeconds = uptime,
            Uptime = LinuxCpuSystemStatisticsService.FormatUptime(uptime),
            History = _cache.GetSnapshot()
        };

        return Task.FromResult(dto);
    }
}