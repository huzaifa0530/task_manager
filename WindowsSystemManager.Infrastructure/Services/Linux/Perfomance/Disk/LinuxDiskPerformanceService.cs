using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Disk;

public sealed class LinuxDiskPerformanceService : IDiskPerformanceService
{
    private readonly LinuxDiskHardwareInfoService _hardware;
    private readonly LinuxDiskMetricCache _cache;

    public LinuxDiskPerformanceService(
        LinuxDiskHardwareInfoService hardware,
        LinuxDiskMetricCache cache)
    {
        _hardware = hardware;
        _cache = cache;
    }

    public List<DiskPerformanceDto> GetDiskPerformance()
    {
        var result = new List<DiskPerformanceDto>();

        foreach (LinuxDiskHardwareInfo disk in _hardware.GetDisks())
        {
            LinuxDiskMetricSnapshot? snapshot = _cache.Get(disk.DeviceName);
            LinuxDiskMetric? metric = snapshot?.Latest;

            result.Add(new DiskPerformanceDto
            {
                DiskNumber = disk.DiskNumber,
                Name = disk.DisplayName,
                Model = disk.Model,
                DriveLetters = disk.MountPoints,   
                Type = disk.Type,
                ActiveTimePercent = metric?.ActiveTimePercent ?? 0,
                AverageResponseTimeMs = metric?.AverageResponseTimeMs ?? 0,
                CapacityGB = disk.CapacityGB,
                FormattedGB = disk.FormattedGB,
                IsSystemDisk = disk.IsSystemDisk,
                HasPageFile = disk.HasPageFile,   
                ReadSpeedKBps = metric?.ReadSpeedKBps ?? 0,
                WriteSpeedKBps = metric?.WriteSpeedKBps ?? 0,
                ActiveTimeHistory = snapshot?.ActiveTimeHistory ?? new(),
                TransferRateHistory = snapshot?.TransferRateHistory ?? new()
            });
        }

        return result;
    }
}