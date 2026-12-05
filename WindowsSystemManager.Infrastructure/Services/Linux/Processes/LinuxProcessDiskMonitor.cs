using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Logging;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Processes;

public sealed class LinuxProcessDiskMonitor
{
    private const string ProcPath = "/proc";
    private const double DiskUnavailable = -1;

    private readonly ILogger<LinuxProcessDiskMonitor> _logger;
    private readonly ConcurrentDictionary<int, DiskSnapshot> _cache = new();

    public LinuxProcessDiskMonitor(ILogger<LinuxProcessDiskMonitor> logger)
    {
        _logger = logger;
    }

    public (double ReadMBps, double WriteMBps) GetDiskUsage(
        int processId,
        long startTicks)
    {
        string ioPath = Path.Combine(
            ProcPath,
            processId.ToString(CultureInfo.InvariantCulture),
            "io");

        long readBytes;
        long writeBytes;

        try
        {
            string[] lines = File.ReadAllLines(ioPath);

            readBytes = -1;
            writeBytes = -1;

            foreach (string line in lines)
            {
                if (line.StartsWith("read_bytes:", StringComparison.Ordinal))
                {
                    readBytes = ParseLong(
                        line["read_bytes:".Length..].Trim());
                }
                else if (line.StartsWith("write_bytes:", StringComparison.Ordinal))
                {
                    writeBytes = ParseLong(
                        line["write_bytes:".Length..].Trim());
                }
            }

            if (readBytes < 0 || writeBytes < 0)
                return (DiskUnavailable, DiskUnavailable);
        }
        catch (FileNotFoundException)
        {
            return (DiskUnavailable, DiskUnavailable);
        }
        catch (DirectoryNotFoundException)
        {
            return (DiskUnavailable, DiskUnavailable);
        }
        catch (UnauthorizedAccessException)
        {
            _logger.LogDebug(
                "No permission to read {IoPath} for process {ProcessId}.",
                ioPath,
                processId);

            return (DiskUnavailable, DiskUnavailable);
        }
        catch (IOException)
        {
            return (DiskUnavailable, DiskUnavailable);
        }

        var current = new DiskSnapshot(
            readBytes,
            writeBytes,
            startTicks,
            DateTime.UtcNow);

        if (!_cache.TryGetValue(processId, out DiskSnapshot? previous))
        {
            _cache[processId] = current;
            return (0, 0);
        }

        if (previous.StartTicks != startTicks)
        {
            _cache[processId] = current;
            return (0, 0);
        }

        double elapsedSeconds =
            (current.Timestamp - previous.Timestamp).TotalSeconds;

        if (elapsedSeconds <= 0 || elapsedSeconds > 60)
        {
            _cache[processId] = current;
            return (0, 0);
        }

        long readDelta = current.ReadBytes - previous.ReadBytes;
        long writeDelta = current.WriteBytes - previous.WriteBytes;

        _cache[processId] = current;

        if (readDelta < 0 || writeDelta < 0)
            return (0, 0);

        double readMBps =
            readDelta / (elapsedSeconds * 1024.0 * 1024.0);
        double writeMBps =
            writeDelta / (elapsedSeconds * 1024.0 * 1024.0);

        return (readMBps, writeMBps);
    }

    public void RemoveProcess(int processId)
    {
        _cache.TryRemove(processId, out _);
    }

    public void CleanupInactive(HashSet<int> activeProcessIds)
    {
        foreach (int cachedId in _cache.Keys)
        {
            if (!activeProcessIds.Contains(cachedId))
                _cache.TryRemove(cachedId, out _);
        }
    }

    private static long ParseLong(string value)
    {
        return long.Parse(value, CultureInfo.InvariantCulture);
    }

    private sealed record DiskSnapshot(
        long ReadBytes,
        long WriteBytes,
        long StartTicks,
        DateTime Timestamp);
}