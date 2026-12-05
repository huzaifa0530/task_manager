
using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using WindowsSystemManager.Application.DTOs.Processes;
using WindowsSystemManager.Application.Interfaces.Processes;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Processes;

public sealed class LinuxProcessService : IProcessService
{
    private readonly LinuxProcessDiskMonitor _diskMonitor;
    private readonly ILogger<LinuxProcessService> _logger;

    public LinuxProcessService(
        LinuxProcessDiskMonitor diskMonitor,
        ILogger<LinuxProcessService> logger)
    {
        _diskMonitor = diskMonitor;
        _logger = logger;
    }
    private const string ProcPath = "/proc";
    private const int ScClockTicks = 2;


    private readonly ConcurrentDictionary<int, ProcessSnapshot> _cpuCache = new();

    private static readonly Lazy<long> ClockTicks =
        new(() =>
        {
            long value = Sysconf(ScClockTicks);

            if (value <= 0)
                throw new InvalidOperationException(
                    "Unable to determine Linux clock ticks.");

            return value;
        });

    private static readonly Lazy<long> BootTime =
        new(ReadBootTime);

    private static readonly Lazy<Dictionary<uint, string>> Users =
        new(ReadUsers);


    [DllImport("libc", EntryPoint = "sysconf", SetLastError = true)]
    private static extern long Sysconf(int name);

    public Task<List<ProcessDto>> GetAllProcesses()
    {
        var processes = new List<ProcessDto>();
        var activeProcessIds = new HashSet<int>();

        try
        {
            long totalCpuTicks = ReadTotalCpuTicks();

            foreach (string directory in Directory.EnumerateDirectories(ProcPath))
            {
                string directoryName = Path.GetFileName(directory);

                if (!int.TryParse(directoryName, out int processId))
                    continue;

                try
                {
                    ProcessDto? process = ReadProcess(
                        processId,
                        totalCpuTicks);
                    if (process is null)
                    {
                        _logger.LogWarning(
                            "Process {ProcessId} was skipped because ReadProcess returned null.",
                            processId);

                        continue;
                    }

                    processes.Add(process);
                    activeProcessIds.Add(processId);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "Failed to read Linux process {ProcessId}.",
                        processId);
                }
            }

            foreach (int cachedId in _cpuCache.Keys)
            {
                if (!activeProcessIds.Contains(cachedId))
                    _cpuCache.TryRemove(cachedId, out _);
            }
            _diskMonitor.CleanupInactive(activeProcessIds);
            processes = processes
                .OrderByDescending(p => p.CPU)
                .ToList();

            _logger.LogInformation(
                "Retrieved {Count} Linux processes.",
                processes.Count);

            return Task.FromResult(processes);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve Linux processes.");
            throw;
        }
    }

    public ProcessDto GetProcessById(int processId)
    {
        try
        {
            long totalCpuTicks = ReadTotalCpuTicks();

            return ReadProcess(processId, totalCpuTicks)
                ?? throw new InvalidOperationException(
                    $"Process {processId} is no longer available.");
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to retrieve Linux process {ProcessId}.",
                processId);

            throw;
        }
    }

    private ProcessDto? ReadProcess(int processId, long totalCpuTicks)
    {
        string processPath = Path.Combine(ProcPath, processId.ToString());

        string statContent = File.ReadAllText(
            Path.Combine(processPath, "stat"));

        string statusContent = File.ReadAllText(
            Path.Combine(processPath, "status"));

        int closingBracket = statContent.LastIndexOf(')');


        if (closingBracket < 0)
            return null;

        int openingBracket = statContent.IndexOf('(');

        if (openingBracket < 0 || openingBracket >= closingBracket)
            return null;

        string processName = statContent[
            (openingBracket + 1)..closingBracket];
        string[] statFields = statContent[
            (closingBracket + 1)..]
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (statFields.Length < 20)
            return null;

        string state = statFields[0];

        long userCpuTicks = ParseLong(statFields[11]);
        long systemCpuTicks = ParseLong(statFields[12]);
        long startTicks = ParseLong(statFields[19]);

        long processCpuTicks = userCpuTicks + systemCpuTicks;

        double cpuUsage = CalculateCpuUsage(
            processId,
            processCpuTicks,
            totalCpuTicks,
            startTicks);

        Dictionary<string, string> status =
            ParseStatus(statusContent);

        long memoryBytes = ReadMemoryBytes(status, "VmRSS");
        long virtualMemoryBytes = ReadMemoryBytes(status, "VmSize");

        uint uid = ReadUid(status);
        string username = Users.Value.TryGetValue(uid, out string? user)
            ? user
            : uid.ToString();

        DateTime startTime = DateTimeOffset
            .FromUnixTimeSeconds(BootTime.Value)
            .AddSeconds(startTicks / (double)ClockTicks.Value)
            .LocalDateTime;

        string processStatus = state switch
        {
            "R" => "Running",
            "S" => "Sleeping",
            "D" => "Waiting",
            "T" or "t" => "Stopped",
            "Z" => "Zombie",
            "I" => "Idle",
            _ => "Unknown"
        };
        (double diskReadMBps, double diskWriteMBps) =
           _diskMonitor.GetDiskUsage(processId, startTicks);
        return new ProcessDto
        {
            ProcessId = processId,
            ProcessName = processName,
            MemoryUsage = memoryBytes,
            StartTime = startTime,
            Status = processStatus,
            CPU = cpuUsage,

            Memory = $"{memoryBytes / (1024.0 * 1024.0):F2} MB",

            Disk = "N/A",
            Network = "N/A",
            GPU = "N/A",
            GPU_engine = "N/A",
            Power_usage = "N/A",
            Power_usage_trend = "N/A",

            username = username,

            DiskReadMBps = diskReadMBps,
            DiskWriteMBps = diskWriteMBps,
            NetworkUploadBytesPerSecond = 0,
            NetworkDownloadBytesPerSecond = 0,
            GPUUsagePercentage = 0,

            SessionId = null,
            SessionStatus = "Unknown"
        };
    }

    private double CalculateCpuUsage(
        int processId,
        long processCpuTicks,
        long totalCpuTicks,
        long startTicks)
    {
        var current = new ProcessSnapshot(
            processCpuTicks,
            totalCpuTicks,
            startTicks);

        if (!_cpuCache.TryGetValue(processId, out ProcessSnapshot previous))
        {
            _cpuCache[processId] = current;
            return 0;
        }

        if (previous.StartTicks != startTicks)
        {
            _cpuCache[processId] = current;
            return 0;
        }

        long processDelta =
            processCpuTicks - previous.ProcessCpuTicks;

        long totalDelta =
            totalCpuTicks - previous.TotalCpuTicks;

        _cpuCache[processId] = current;

        if (processDelta < 0 || totalDelta <= 0)
            return 0;

        double percentage =
            (double)processDelta / totalDelta * 100.0;

        return Math.Clamp(percentage, 0, 100);
    }

    private static long ReadTotalCpuTicks()
    {
        string cpuLine = File.ReadLines(
            Path.Combine(ProcPath, "stat"))
            .First(line => line.StartsWith("cpu "));

        string[] fields = cpuLine.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries);
        return fields
            .Skip(1)
            .Take(8)
            .Select(ParseLong)
            .Sum();
    }

    private static long ReadBootTime()
    {
        string line = File.ReadLines(
            Path.Combine(ProcPath, "stat"))
            .First(x => x.StartsWith("btime "));

        return ParseLong(line.Split(' ')[1]);
    }

    private static Dictionary<string, string> ParseStatus(
        string content)
    {
        var result = new Dictionary<string, string>();

        foreach (string line in content.Split('\n'))
        {
            int separator = line.IndexOf(':');

            if (separator <= 0)
                continue;

            string key = line[..separator].Trim();
            string value = line[(separator + 1)..].Trim();

            result[key] = value;
        }

        return result;
    }

    private static long ReadMemoryBytes(
        Dictionary<string, string> status,
        string key)
    {
        if (!status.TryGetValue(key, out string? value))
            return 0;

        string number = value.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries)[0];

        return ParseLong(number) * 1024;
    }

    private static uint ReadUid(Dictionary<string, string> status)
    {
        if (!status.TryGetValue("Uid", out string? value))
            return 0;

        string[] uidValues = value.Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries);

        if (uidValues.Length == 0)
            return 0;

        return uint.Parse(
            uidValues[0],
            CultureInfo.InvariantCulture);
    }

    private static Dictionary<uint, string> ReadUsers()
    {
        var users = new Dictionary<uint, string>();

        foreach (string line in File.ReadLines("/etc/passwd"))
        {
            string[] fields = line.Split(':');

            if (fields.Length < 3)
                continue;

            if (uint.TryParse(fields[2], out uint uid))
                users[uid] = fields[0];
        }

        return users;
    }

    private static long ParseLong(string value)
    {
        return long.Parse(
            value,
            CultureInfo.InvariantCulture);
    }

    private sealed record ProcessSnapshot(
        long ProcessCpuTicks,
        long TotalCpuTicks,
        long StartTicks);
}
