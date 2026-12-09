
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WindowsSystemManager.Application.DTOs.Processes;
using WindowsSystemManager.Application.Interfaces.Processes;

namespace WindowsSystemManager.Application.Services.Processes;

public class ProcessGroupingService : IProcessGroupingService
{
    public List<GroupedProcessDto> GroupProcesses(
        IEnumerable<ProcessDto> processes)
    {
        StringComparer comparer = OperatingSystem.IsWindows()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        return processes
            .GroupBy(GetGroupingKey, comparer)
            .Select(group =>
            {
                List<ProcessDto> items = group.ToList();
                ProcessDto first = items[0];

                return new GroupedProcessDto
                {
                    ApplicationName = GetApplicationName(first),
                    ExecutablePath = first.ExecutablePath,
                    ProcessCount = items.Count,
                    TotalMemoryUsage = items.Sum(p => p.MemoryUsage),
                    TotalCpu = SumAvailable(items.Select(p => p.CPU)),
                    TotalDiskReadMBps = SumAvailable(items.Select(p => p.DiskReadMBps)),
                    TotalDiskWriteMBps = SumAvailable(items.Select(p => p.DiskWriteMBps)),
                    TotalNetworkUploadBytesPerSecond = SumAvailable(items.Select(p => p.NetworkUploadBytesPerSecond)),
                    TotalNetworkDownloadBytesPerSecond = SumAvailable(items.Select(p => p.NetworkDownloadBytesPerSecond)),
                    TotalGpuUsagePercentage = SumAvailable(items.Select(p => p.GPUUsagePercentage)),
                    Processes = items.OrderByDescending(p => p.MemoryUsage).ToList()
                };
            })
            .OrderByDescending(p => p.TotalMemoryUsage)
            .ToList();
    }

    private static string GetGroupingKey(ProcessDto process)
    {
        if (!string.IsNullOrWhiteSpace(process.ExecutablePath))
            return process.ExecutablePath.Trim();

        return $"name:{process.ProcessName}";
    }

    private static string GetApplicationName(ProcessDto process)
    {
        if (!string.IsNullOrWhiteSpace(process.ExecutablePath))
        {
            string name = Path.GetFileNameWithoutExtension(
                process.ExecutablePath);

            if (!string.IsNullOrWhiteSpace(name))
                return name;
        }

        return Path.GetFileNameWithoutExtension(process.ProcessName);
    }

    private static double SumAvailable(IEnumerable<double> values)
    {
        double[] available = values
            .Where(value => value >= 0 && double.IsFinite(value))
            .ToArray();

        return available.Length == 0 ? -1 : available.Sum();
    }
}
