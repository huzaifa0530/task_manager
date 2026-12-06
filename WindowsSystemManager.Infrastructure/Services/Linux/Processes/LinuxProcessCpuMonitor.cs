
using System.Collections.Concurrent;
using System.Globalization;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Processes;

public sealed class LinuxProcessCpuMonitor
{
    private const string ProcPath = "/proc";

    private readonly ConcurrentDictionary<int, ProcessSnapshot> _snapshots = new();
    private readonly object _lock = new();

    public long ReadTotalCpuTicks()
    {
        string cpuLine = File.ReadLines(Path.Combine(ProcPath, "stat"))
            .First(line => line.StartsWith("cpu ", StringComparison.Ordinal));

        return cpuLine
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Skip(1)
            .Take(8)
            .Select(ParseLong)
            .Sum();
    }

    public double GetCpuUsage(
        int processId,
        long processCpuTicks,
        long totalCpuTicks,
        long startTicks)
    {
        var current = new ProcessSnapshot(
            processCpuTicks,
            totalCpuTicks,
            startTicks);

        lock (_lock)
        {
            if (!_snapshots.TryGetValue(processId, out ProcessSnapshot? previous) ||
                previous.StartTicks != startTicks)
            {
                _snapshots[processId] = current;
                return 0;
            }

            long processDelta = processCpuTicks - previous.ProcessCpuTicks;
            long totalDelta = totalCpuTicks - previous.TotalCpuTicks;

            _snapshots[processId] = current;

            if (processDelta < 0 || totalDelta <= 0)
                return 0;

            return Math.Clamp(
                (double)processDelta / totalDelta * 100.0,
                0,
                100);
        }
    }

    public void CleanupInactive(HashSet<int> activeProcessIds)
    {
        foreach (int processId in _snapshots.Keys)
        {
            if (!activeProcessIds.Contains(processId))
                _snapshots.TryRemove(processId, out _);
        }
    }

    private static long ParseLong(string value)
    {
        return long.Parse(value, CultureInfo.InvariantCulture);
    }

    private sealed record ProcessSnapshot(
        long ProcessCpuTicks,
        long TotalCpuTicks,
        long StartTicks);
}
