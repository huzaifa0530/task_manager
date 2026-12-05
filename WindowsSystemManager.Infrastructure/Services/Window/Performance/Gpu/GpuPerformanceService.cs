using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;
namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Gpu;

public sealed class GpuPerformanceService : IGpuPerformanceService
{
    private readonly GpuHistoryCache _cache;
    private readonly GpuHardwareInfoService _hardware;
    public GpuPerformanceService(GpuHistoryCache cache, GpuHardwareInfoService hardware)
    {
        _cache = cache;
        _hardware = hardware;
    }
    public Task<GpuPerformanceDto> GetGpuPerformanceAsync()
    {
        var current = _cache.GetCurrent();
        var hardware = _hardware.GetGpuHardwareInfo();
        var history = _cache.GetHistory();
        var dto = new GpuPerformanceDto
        {
            Name = hardware.Name,
            DriverVersion = hardware.DriverVersion,
            DriverDate = hardware.DriverDate,
            DirectXVersion = hardware.DirectXVersion,       // <-- ADDED
            FeatureLevel = hardware.FeatureLevel,           // <-- ADDED
            PhysicalLocation = hardware.PhysicalLocation,
            Usage3D = current.Usage3D,
            UsageCopy = current.UsageCopy,
            UsageVideoDecode = current.UsageVideoDecode,
            UsageVideoProcessing = current.UsageVideoProcessing,
            DedicatedMemoryUsed = current.DedicatedMemoryUsed,
            SharedMemoryUsed = current.SharedMemoryUsed,
            DedicatedMemoryTotal = hardware.DedicatedMemoryTotal, // <-- ADDED
            SharedMemoryTotal = hardware.SharedMemoryTotal,       // <-- ADDED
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