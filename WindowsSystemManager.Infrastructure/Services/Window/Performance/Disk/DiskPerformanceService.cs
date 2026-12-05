using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Disk;

public sealed class DiskPerformanceService : IDiskPerformanceService
{
    private readonly DiskMetricCache _cache;
    private readonly DiskHardwareInfoService _hardware;

    public DiskPerformanceService(DiskMetricCache cache, DiskHardwareInfoService hardware)
    {
        _cache = cache;
        _hardware = hardware;
    }

    public List<DiskPerformanceDto> GetDiskPerformance()
    {
        return _hardware.GetDisks().Select(disk =>
        {
            var metric = _cache.GetCurrent(disk.DiskNumber);
            var history = _cache.GetHistory(disk.DiskNumber);
            return new DiskPerformanceDto
            {
                DiskNumber = disk.DiskNumber,
                Name = disk.Name,
                Model = disk.Model,
                DriveLetters = disk.DriveLetters,
                Type = disk.Type,
                ActiveTimePercent = metric.ActiveTimePercent,
                AverageResponseTimeMs = metric.AverageResponseTimeMs,
                CapacityGB = disk.CapacityGB,
                FormattedGB = disk.FormattedGB,
                IsSystemDisk = disk.IsSystemDisk,
                HasPageFile = disk.HasPageFile,
                ReadSpeedKBps = metric.ReadSpeedKBps,
                WriteSpeedKBps = metric.WriteSpeedKBps,
                ActiveTimeHistory = history.Select(x => new DiskHistoryDto
                {
                    Timestamp = x.Timestamp,
                    Value = x.ActiveTimePercent
                }).ToList(),
                TransferRateHistory = history.Select(x => new DiskHistoryDto
                {
                    Timestamp = x.Timestamp,
                    Value = x.TransferRateKBps
                }).ToList()
            };
        }).ToList();
    }
}
