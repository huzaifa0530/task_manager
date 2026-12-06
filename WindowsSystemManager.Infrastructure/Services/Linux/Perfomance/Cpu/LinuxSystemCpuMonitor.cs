using System.Globalization;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Cpu;

public sealed class LinuxSystemCpuMonitor
{
    private readonly object _lock = new();
    private long _previousTotal;
    private long _previousIdle;
    private bool _hasPrevious;

    public double ReadUtilization()
    {
        (long total, long idle) = ReadTicks();

        lock (_lock)
        {
            if (!_hasPrevious)
            {
                _previousTotal = total;
                _previousIdle = idle;
                _hasPrevious = true;
                return 0;
            }

            long totalDelta = total - _previousTotal;
            long idleDelta = idle - _previousIdle;

            _previousTotal = total;
            _previousIdle = idle;

            if (totalDelta <= 0 || idleDelta < 0)
                return 0;

            return Math.Clamp(
                (totalDelta - idleDelta) / (double)totalDelta * 100.0,
                0,
                100);
        }
    }

    private static (long Total, long Idle) ReadTicks()
    {
        string line = File.ReadLines("/proc/stat")
            .First(l => l.StartsWith("cpu ", StringComparison.Ordinal));

        long[] values = line
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Skip(1)
            .Take(8)
            .Select(v => long.Parse(v, CultureInfo.InvariantCulture))
            .ToArray();

        long idle = values[3] + (values.Length > 4 ? values[4] : 0);
        return (values.Sum(), idle);
    }
}