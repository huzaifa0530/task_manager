using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Gpu;

public sealed class LinuxGpuMonitor : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);
    private const long TrendWindowNs = 120_000_000_000; 

    private readonly DrmFdinfoReader _drm;
    private readonly SysfsGpuReader _sysfs;
    private readonly NvmlClient _nvml;
    private readonly LinuxGpuUsageCache _cache;
    private readonly ILogger<LinuxGpuMonitor> _logger;

    private readonly Dictionary<string, Queue<(long Ns, double Watts)>> _powerHistory = new();
    private bool _usageSourceSeen;

    public LinuxGpuMonitor(
        DrmFdinfoReader drm, SysfsGpuReader sysfs, NvmlClient nvml,
        LinuxGpuUsageCache cache, ILogger<LinuxGpuMonitor> logger)
    {
        _drm = drm;
        _sysfs = sysfs;
        _nvml = nvml;
        _cache = cache;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        using var timer = new PeriodicTimer(Interval);

        try
        {
            do
            {
                try { RefreshOnce((long)(Stopwatch.GetTimestamp() * (1e9 / Stopwatch.Frequency))); }
                catch (Exception ex) { _logger.LogError(ex, "Linux GPU refresh failed."); }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }
    }

    public void RefreshOnce(long nowNs)
    {
        var scan = _drm.Scan(nowNs);
        var processes = new Dictionary<int, GpuProcessReading>(scan.Processes);
        var devices = _sysfs.Read(nowNs);

        var known = new HashSet<int>(scan.Readable);
        known.ExceptWith(scan.Pending);

        var nvml = _nvml.Read();
        if (nvml is not null)
        {
            devices.RemoveAll(d => d.Vendor == "NVIDIA");
            devices.AddRange(nvml.Value.Devices);

            foreach (var (pid, reading) in nvml.Value.Processes)
            {
                if (!processes.TryGetValue(pid, out var existing) || reading.UsagePercent > existing.UsagePercent)
                    processes[pid] = reading;
            }
        }
        else
        {
            known.ExceptWith(scan.Unsupported);
        }

        known.UnionWith(processes.Keys);
        _usageSourceSeen |= scan.StatsSeen || nvml is not null;

        _cache.Set(new GpuSnapshot(
            _usageSourceSeen, processes, known, devices.Select(d => BuildInfo(d, nowNs)).ToList()));
    }

    private GpuDeviceInfo BuildInfo(GpuDeviceReading device, long nowNs)
    {
        string level = "N/A", trend = "N/A";

        if (device.PowerWatts is double watts)
        {
            if (!_powerHistory.TryGetValue(device.Id, out var history))
                _powerHistory[device.Id] = history = new Queue<(long, double)>();

            history.Enqueue((nowNs, watts));
            while (history.Count > 0 && history.Peek().Ns < nowNs - TrendWindowNs)
                history.Dequeue();

            if (device.PowerLimitWatts is double limit)
            {
                level = GpuPowerLevels.FromPercentOfLimit(watts / limit * 100);
                trend = GpuPowerLevels.FromPercentOfLimit(history.Average(h => h.Watts) / limit * 100);
            }
        }

        return new GpuDeviceInfo(
            device.Id, device.Vendor, device.Name,
            device.BusyPercent, device.PowerWatts, device.PowerLimitWatts, level, trend);
    }
}