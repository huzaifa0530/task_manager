using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Gpu;

public sealed class LinuxGpuPerformanceService : IGpuPerformanceService
{
    private readonly LinuxGpuHistoryCache _cache;
    private readonly LinuxGpuHardwareInfoService _hardware;

    public LinuxGpuPerformanceService(
        LinuxGpuHistoryCache cache,
        LinuxGpuHardwareInfoService hardware)
    {
        _cache = cache;
        _hardware = hardware;
    }

    public Task<GpuPerformanceDto> GetGpuPerformanceAsync()
    {
        LinuxGpuMetric current = _cache.GetCurrent();
        LinuxGpuHardwareInfo hardware = _hardware.GetHardware(_hardware.SelectPrimary());

        var dto = new GpuPerformanceDto
        {
            Name = hardware.Name,
            DriverVersion = hardware.DriverVersion,
            DriverDate = hardware.DriverDate,
            PhysicalLocation = hardware.PhysicalLocation,
            Usage3D = current.Usage3D,
            UsageCopy = current.UsageCopy,
            UsageVideoDecode = current.UsageVideoDecode,
            UsageVideoProcessing = current.UsageVideoProcessing,
            DedicatedMemoryUsed = current.DedicatedMemoryUsed,
            SharedMemoryUsed = current.SharedMemoryUsed,
            DedicatedMemoryTotal = hardware.DedicatedMemoryTotal,
            SharedMemoryTotal = hardware.SharedMemoryTotal,
            History = _cache.GetHistory()
        };

        return Task.FromResult(dto);
    }
}