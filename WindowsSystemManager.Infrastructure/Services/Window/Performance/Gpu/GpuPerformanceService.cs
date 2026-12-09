
using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Gpu;

public sealed class GpuPerformanceService : IGpuPerformanceService
{
    private readonly GpuHistoryCache _cache;
    private readonly Lazy<GpuHardwareInfo> _hardware;

    public GpuPerformanceService(
        GpuHistoryCache cache,
        GpuHardwareInfoService hardware)
    {
        _cache = cache;
        _hardware = new Lazy<GpuHardwareInfo>(
            hardware.GetGpuHardwareInfo);
    }

    public Task<GpuPerformanceDto> GetGpuPerformanceAsync()
    {
        var current = _cache.GetCurrent();
        var hardware = _hardware.Value;
        var history = _cache.GetHistory();

        var dto = new GpuPerformanceDto
        {
            Name = hardware.Name,
            DriverVersion = hardware.DriverVersion,
            DriverDate = hardware.DriverDate,
            DirectXVersion = hardware.DirectXVersion,
            FeatureLevel = hardware.FeatureLevel,
            PhysicalLocation = hardware.PhysicalLocation,
            Usage3D = current.Usage3D,
            UsageCopy = current.UsageCopy,
            UsageVideoDecode = current.UsageVideoDecode,
            UsageVideoProcessing = current.UsageVideoProcessing,
            DedicatedMemoryUsed = current.DedicatedMemoryUsed,
            SharedMemoryUsed = current.SharedMemoryUsed,
            DedicatedMemoryTotal = hardware.DedicatedMemoryTotal,
            SharedMemoryTotal = hardware.SharedMemoryTotal,
            History = history.Select(x => new GpuHistoryDto
            {
                Timestamp = x.Timestamp,
                Usage3D = x.Usage3D,
                UsageCopy = x.UsageCopy,
                UsageVideoDecode = x.UsageVideoDecode,
                UsageVideoProcessing = x.UsageVideoProcessing
            }).ToList()
        };

        return Task.FromResult(dto);
    }
}
