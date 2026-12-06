using System.Collections.Concurrent;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Processes;

public sealed record LinuxPowerMetric(string PowerUsage, string PowerTrend, double EstimatedScore);

// Same model as your Windows PowerUsageMonitor: a score from CPU, GPU and disk,
// and a trend = the average score of the last 2 minutes.
// Inputs that could not be measured (negative values) count as 0.
public sealed class LinuxPowerUsageMonitor
{
    private const int HistoryDurationSeconds = 120;

    private readonly ConcurrentDictionary<int, ProcessPowerHistory> _processHistories = new();

    public LinuxPowerMetric Calculate(
        int processId,
        double cpuUsage,
        double gpuUsage,
        double readMBps,
        double writeMBps)
    {
        double diskActivity = Math.Clamp(Math.Max(0, readMBps) + Math.Max(0, writeMBps), 0, 100);

        double score =
            (Math.Clamp(cpuUsage, 0, 100) * 0.55) +
            (Math.Clamp(gpuUsage, 0, 100) * 0.30) +
            (diskActivity * 0.15);

        score = Math.Clamp(score, 0, 100);

        var history = _processHistories.GetOrAdd(processId, _ => new ProcessPowerHistory());
        double averageScore = history.AddAndGetAverage(score, DateTime.UtcNow);

        return new LinuxPowerMetric(GetPowerLevel(score), GetPowerLevel(averageScore), score);
    }

    private static string GetPowerLevel(double score) => score switch
    {
        < 3 => "Very low",
        < 10 => "Low",
        < 30 => "Moderate",
        < 60 => "High",
        _ => "Very high"
    };

    public void RemoveExitedProcesses(HashSet<int> activeProcessIds)
    {
        foreach (int processId in _processHistories.Keys)
        {
            if (!activeProcessIds.Contains(processId))
                _processHistories.TryRemove(processId, out _);
        }
    }

    private sealed class ProcessPowerHistory
    {
        private readonly object _lock = new();
        private readonly Queue<(DateTime Timestamp, double Score)> _samples = new();

        public double AddAndGetAverage(double score, DateTime timestamp)
        {
            lock (_lock)
            {
                _samples.Enqueue((timestamp, score));

                DateTime cutoff = timestamp.AddSeconds(-HistoryDurationSeconds);
                while (_samples.Count > 0 && _samples.Peek().Timestamp < cutoff)
                    _samples.Dequeue();

                return _samples.Average(x => x.Score);
            }
        }
    }
}