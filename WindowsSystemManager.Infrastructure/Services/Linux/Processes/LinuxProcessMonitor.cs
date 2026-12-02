
using System.Globalization;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Processes;

public sealed class LinuxProcessMonitor
{
    private const string ProcDirectory = "/proc";

    private readonly object _lock = new();
    private readonly Dictionary<int, ProcessCpuSnapshot> _previousSamples = new();

    private readonly long _clockTicks;
    private readonly DateTimeOffset _bootTime;

    public LinuxProcessMonitor()
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException(
                "LinuxProcessMonitor can only run on Linux.");
        }

        _clockTicks = sysconf(2); 

        if (_clockTicks <= 0)
            throw new InvalidOperationException("Unable to determine Linux clock ticks.");

        _bootTime = ReadBootTime();
    }

    public IReadOnlyList<LinuxProcessInfo> GetProcesses()
    {
        var totalCpuTicks = ReadTotalCpuTicks();
        var processes = new List<LinuxProcessInfo>();

        foreach (var directory in Directory.EnumerateDirectories(ProcDirectory))
        {
            var directoryName = Path.GetFileName(directory);

            if (!int.TryParse(directoryName, out var processId))
                continue;

            try
            {
                var stat = File.ReadAllText(
                    Path.Combine(directory, "stat"));

                var status = File.ReadAllLines(
                    Path.Combine(directory, "status"));

                var commandLine = ReadCommandLine(processId);

                var closingBracket = stat.LastIndexOf(')');

                if (closingBracket < 0)
                    continue;

                var fields = stat[(closingBracket + 1)..]
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries);

                if (fields.Length < 20)
                    continue;

                int openingBracket = stat.IndexOf('(');

                if (openingBracket < 0 || openingBracket >= closingBracket)
                    continue;

                var processName = stat[(openingBracket + 1)..closingBracket];

                var state = fields[0];

                var userTicks = ParseLong(fields[11]);
                var systemTicks = ParseLong(fields[12]);
                var startTicks = ParseLong(fields[19]);

                var processCpuTicks = userTicks + systemTicks;

                var memory = ReadMemory(status);
                var uid = ReadUid(status);

                var cpuUsage = CalculateCpuUsage(
                    processId,
                    processCpuTicks,
                    totalCpuTicks);

                processes.Add(new LinuxProcessInfo
                {
                    ProcessId = processId,
                    ProcessName = processName,
                    CpuUsagePercent = cpuUsage,
                    MemoryUsageBytes = memory.Rss,
                    VirtualMemoryBytes = memory.Virtual,
                    Status = state,
                    Username = GetUsername(uid),
                    StartTime = _bootTime.AddSeconds(
                        startTicks / (double)_clockTicks),
                    CommandLine = commandLine
                });
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (FormatException)
            {
            }
        }

        return processes
            .OrderByDescending(p => p.CpuUsagePercent)
            .ToList();
    }

    private double CalculateCpuUsage(
        int processId,
        long processCpuTicks,
        long totalCpuTicks)
    {
        lock (_lock)
        {
            if (!_previousSamples.TryGetValue(processId, out var previous))
            {
                _previousSamples[processId] = new ProcessCpuSnapshot(
                    processCpuTicks, totalCpuTicks);

                return 0;
            }

            var processDelta = processCpuTicks - previous.ProcessTicks;
            var totalDelta = totalCpuTicks - previous.TotalCpuTicks;

            _previousSamples[processId] = new ProcessCpuSnapshot(
                processCpuTicks, totalCpuTicks);

            if (processDelta < 0 || totalDelta <= 0)
                return 0;

            return Math.Clamp(
                (double)processDelta / totalDelta *
                Environment.ProcessorCount * 100,
                0,
                100);
        }
    }

    private static long ReadTotalCpuTicks()
    {
        var firstLine = File.ReadLines("/proc/stat").First();

        var fields = firstLine.Split(
            ' ', StringSplitOptions.RemoveEmptyEntries);
        return fields.Skip(1)
            .Take(8)
            .Select(ParseLong)
            .Sum();
    }

    private static (long Rss, long Virtual) ReadMemory(
        string[] status)
    {
        long rss = 0;
        long virtualMemory = 0;

        foreach (var line in status)
        {
            if (line.StartsWith("VmRSS:", StringComparison.Ordinal))
                rss = ParseMemoryLine(line);

            if (line.StartsWith("VmSize:", StringComparison.Ordinal))
                virtualMemory = ParseMemoryLine(line);
        }

        return (rss, virtualMemory);
    }

    private static long ParseMemoryLine(string line)
    {
        var parts = line.Split(
            ' ', StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length < 2)
            return 0;

        return long.TryParse(parts[1], out var kb)
            ? kb * 1024
            : 0;
    }

    private static uint ReadUid(string[] status)
    {
        var line = status.FirstOrDefault(
            x => x.StartsWith("Uid:", StringComparison.Ordinal));

        if (line is null)
            return 0;

        var parts = line.Split(
            ' ', StringSplitOptions.RemoveEmptyEntries);

        return parts.Length > 1 &&
               uint.TryParse(parts[1], out var uid)
            ? uid
            : 0;
    }

    private static string GetUsername(uint uid)
    {
        try
        {
            foreach (var line in File.ReadLines("/etc/passwd"))
            {
                var parts = line.Split(':');

                if (parts.Length >= 3 &&
                    uint.TryParse(parts[2], out var userId) &&
                    userId == uid)
                {
                    return parts[0];
                }
            }
        }
        catch (IOException)
        {
        }

        return uid.ToString(CultureInfo.InvariantCulture);
    }

    private static string ReadCommandLine(int processId)
    {
        var path = Path.Combine(
            ProcDirectory, processId.ToString(), "cmdline");

        var bytes = File.ReadAllBytes(path);

        return System.Text.Encoding.UTF8
            .GetString(bytes)
            .Replace('\0', ' ')
            .Trim();
    }

    private static DateTimeOffset ReadBootTime()
    {
        var line = File.ReadLines("/proc/stat")
            .First(x => x.StartsWith("btime "));

        var unixTime = long.Parse(
            line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]);

        return DateTimeOffset.FromUnixTimeSeconds(unixTime);
    }

    private static long ParseLong(string value)
    {
        return long.Parse(value, CultureInfo.InvariantCulture);
    }

    [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "sysconf")]
    private static extern long sysconf(int name);

    private sealed record ProcessCpuSnapshot(
        long ProcessTicks,
        long TotalCpuTicks);
}

public sealed class LinuxProcessInfo
{
    public int ProcessId { get; init; }
    public string ProcessName { get; init; } = string.Empty;
    public double CpuUsagePercent { get; init; }
    public long MemoryUsageBytes { get; init; }
    public long VirtualMemoryBytes { get; init; }
    public string Status { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public DateTimeOffset StartTime { get; init; }
    public string CommandLine { get; init; } = string.Empty;
}
