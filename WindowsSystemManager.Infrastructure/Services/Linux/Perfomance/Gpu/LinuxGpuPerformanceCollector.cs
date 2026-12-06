using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WindowsSystemManager.Infrastructure.Services.Linux.Gpu;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Gpu;

public sealed class LinuxGpuPerformanceCollector : BackgroundService
{
    // ASSUMPTION: 1 second sampling. Your LinuxGpuMonitor refreshes every 2 s,
    // so busy % changes every second sample. Use 2 s here for smoother history.
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private readonly LinuxGpuUsageCache _usage;
    private readonly LinuxGpuHardwareInfoService _hardware;
    private readonly LinuxGpuMemoryReader _memory;
    private readonly LinuxNvmlPerformanceReader _nvml;
    private readonly LinuxGpuHistoryCache _cache;
    private readonly ILogger<LinuxGpuPerformanceCollector> _logger;

    public LinuxGpuPerformanceCollector(
        LinuxGpuUsageCache usage,
        LinuxGpuHardwareInfoService hardware,
        LinuxGpuMemoryReader memory,
        LinuxNvmlPerformanceReader nvml,
        LinuxGpuHistoryCache cache,
        ILogger<LinuxGpuPerformanceCollector> logger)
    {
        _usage = usage;
        _hardware = hardware;
        _memory = memory;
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
            do { Sample(); }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Sample()
    {
        try
        {
            GpuDeviceInfo? device = _hardware.SelectPrimary();

            if (device is null)
            {
                _cache.Update(new LinuxGpuMetric(null, null, null, null, 0, 0));
                return;
            }

            LinuxGpuHardwareInfo hardware = _hardware.GetHardware(device);

            double? busy = device.BusyPercent;

     
            GpuSnapshot snapshot = _usage.Get();
            if (busy is null && snapshot.Available && snapshot.Devices.Count == 1)
                busy = Math.Min(100, snapshot.Processes.Values.Sum(p => p.UsagePercent));

            double? decoder = null;
            double? encoder = null;

            if (hardware.NvmlIndex is int index && _nvml.GetVideoUtilization(index) is var video && video.HasValue)
            {
                encoder = video.Value.Encoder;
                decoder = video.Value.Decoder;
            }

            (long dedicated, long shared) = _memory.ReadUsed(hardware);

            _cache.Update(new LinuxGpuMetric(busy, null, decoder, encoder, dedicated, shared));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to sample Linux GPU performance.");
        }
    }
}