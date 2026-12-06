using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Disk;

public sealed class LinuxDiskMonitor : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private const double SectorBytes = 512.0;

    private readonly LinuxDiskStatsReader _reader;
    private readonly LinuxDiskMetricCache _cache;
    private readonly ILogger<LinuxDiskMonitor> _logger;

    private readonly Dictionary<string, (LinuxDiskStats Stats, DateTime Time)> _previous =
        new(StringComparer.Ordinal);

    public LinuxDiskMonitor(
        LinuxDiskStatsReader reader,
        LinuxDiskMetricCache cache,
        ILogger<LinuxDiskMonitor> logger)
    {
        _reader = reader;
        _cache = cache;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        try
        {
            Sample();

            while (await timer.WaitForNextTickAsync(stoppingToken))
                Sample();
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Sample()
    {
        try
        {
            DateTime now = DateTime.UtcNow;
            var active = new HashSet<string>(StringComparer.Ordinal);

            foreach (LinuxDiskStats current in _reader.Read())
            {
                active.Add(current.Name);

                if (_previous.TryGetValue(current.Name, out var prev))
                {
                    LinuxDiskMetric? metric = Calculate(prev.Stats, current, (now - prev.Time).TotalSeconds);

                    if (metric is not null)
                        _cache.Update(current.Name, metric);
                }

                _previous[current.Name] = (current, now);
            }

            foreach (string gone in _previous.Keys.Where(k => !active.Contains(k)).ToList())
            {
                _previous.Remove(gone);
                _cache.Remove(gone);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to sample Linux disk statistics.");
        }
    }

    private static LinuxDiskMetric? Calculate(
        LinuxDiskStats prev,
        LinuxDiskStats cur,
        double elapsedSeconds)
    {
        if (elapsedSeconds <= 0)
            return null;

        long busyMs = cur.IoTimeMs - prev.IoTimeMs;
        long readSectors = cur.SectorsRead - prev.SectorsRead;
        long writeSectors = cur.SectorsWritten - prev.SectorsWritten;
        long ios = (cur.ReadsCompleted - prev.ReadsCompleted) +
                   (cur.WritesCompleted - prev.WritesCompleted);
        long ioTimeMs = (cur.ReadTimeMs - prev.ReadTimeMs) +
                        (cur.WriteTimeMs - prev.WriteTimeMs);

        if (busyMs < 0 || readSectors < 0 || writeSectors < 0 || ios < 0 || ioTimeMs < 0)
            return null;

        double activePercent = Math.Clamp(busyMs / (elapsedSeconds * 1000.0) * 100.0, 0, 100);
        double responseMs = ios > 0 ? ioTimeMs / (double)ios : 0;

        return new LinuxDiskMetric(
            activePercent,
            responseMs,
            readSectors * SectorBytes / 1024.0 / elapsedSeconds,
            writeSectors * SectorBytes / 1024.0 / elapsedSeconds);
    }
}