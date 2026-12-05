using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;
namespace WindowsSystemManager.Infrastructure.Services.Window.Performance;

public sealed class PerformanceHeaderService : IPerformanceHeaderService
{
    private readonly ISystemCpuPerformanceService _cpuService;
    private readonly IGpuPerformanceService _gpuService;
    private readonly IMemoryPerformanceService _memoryService;
    private readonly IDiskPerformanceService _diskService;
    private readonly INetworkPerformanceService _networkService;

    public PerformanceHeaderService(
        ISystemCpuPerformanceService cpuService,
        IGpuPerformanceService gpuService,
        IMemoryPerformanceService memoryService,
        IDiskPerformanceService diskService,
        INetworkPerformanceService networkService)
    {
        _cpuService = cpuService;
        _gpuService = gpuService;
        _memoryService = memoryService;
        _diskService = diskService;
        _networkService = networkService;
    }

    public async Task<PerformanceHeaderDto> GetPerformanceHeaderAsync()
    {
        var cpuTask = _cpuService.GetCpuPerformanceAsync();
        var gpuTask = _gpuService.GetGpuPerformanceAsync();

        var memory = _memoryService.GetMemoryPerformance();
        var disks = _diskService.GetDiskPerformance();
        var network = _networkService.GetWifiPerformance();

        await Task.WhenAll(cpuTask, gpuTask);

        var cpu = await cpuTask;
        var gpu = await gpuTask;

        double gpuUtilization = new[]
        {
            gpu.Usage3D ?? 0,
            gpu.UsageCopy ?? 0,
            gpu.UsageVideoDecode ?? 0,
            gpu.UsageVideoProcessing ?? 0
        }.Max();

        double diskUtilization = disks.Count > 0
            ? disks.Max(d => d.ActiveTimePercent)
            : 0;

        return new PerformanceHeaderDto
        {
            CPUUtilization = cpu.Utilization,
            GPUUtilization = gpuUtilization,
            MemoryUtilization = memory.UsagePercentage,
            DiskActiveTimePercent = diskUtilization,
            NetworkSendKbps = network.SendKbps,
            NetworkReceiveKbps = network.ReceiveKbps,
            NetworkTotalKbps = network.SendKbps + network.ReceiveKbps
        };
    }
}