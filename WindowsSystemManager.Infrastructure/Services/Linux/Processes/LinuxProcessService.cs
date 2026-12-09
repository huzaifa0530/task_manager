
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using WindowsSystemManager.Application.DTOs.Processes;
using WindowsSystemManager.Application.Interfaces.Processes;
using WindowsSystemManager.Infrastructure.Services.Linux.Gpu;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Processes;

public sealed class LinuxProcessService : IProcessService
{
    private const string ProcPath = "/proc";
    private const int ScClockTicks = 2;

    private readonly LinuxProcessCpuMonitor _cpuMonitor;
    private readonly LinuxProcessDiskMonitor _diskMonitor;
    private readonly LinuxProcessNetworkMonitor _networkMonitor;
    private readonly LinuxProcessMemoryMonitor _memoryMonitor;
    private readonly LinuxGpuUsageCache _gpuCache;
    private readonly LinuxPowerUsageMonitor _powerMonitor;
    private readonly ILogger<LinuxProcessService> _logger;

    private static readonly Lazy<long> ClockTicks = new(() =>
    {
        long value = Sysconf(ScClockTicks);

        if (value <= 0)
            throw new InvalidOperationException(
                "Unable to determine Linux clock ticks.");

        return value;
    });

    private static readonly Lazy<long> BootTime = new(ReadBootTime);

    private static readonly Lazy<Dictionary<uint, string>> Users =
        new(ReadUsers);

    public LinuxProcessService(
        LinuxProcessCpuMonitor cpuMonitor,
        LinuxProcessDiskMonitor diskMonitor,
        LinuxProcessNetworkMonitor networkMonitor,
        LinuxProcessMemoryMonitor memoryMonitor,
        LinuxGpuUsageCache gpuCache,
        LinuxPowerUsageMonitor powerMonitor,
        ILogger<LinuxProcessService> logger)
    {
        _cpuMonitor = cpuMonitor;
        _diskMonitor = diskMonitor;
        _networkMonitor = networkMonitor;
        _memoryMonitor = memoryMonitor;
        _gpuCache = gpuCache;
        _powerMonitor = powerMonitor;
        _logger = logger;
    }

    [DllImport("libc", EntryPoint = "getsid", SetLastError = true)]
    private static extern int GetSessionId(int processId);

    [DllImport("libc", EntryPoint = "sysconf", SetLastError = true)]
    private static extern long Sysconf(int name);

    public Task<List<ProcessDto>> GetAllProcesses()
    {
        var processes = new List<ProcessDto>();
        var activeProcessIds = new HashSet<int>();

        try
        {
            Dictionary<uint, string> sessionStatuses = ReadLoginSessions();

            long totalCpuTicks = _cpuMonitor.ReadTotalCpuTicks();

            foreach (string directory in Directory.EnumerateDirectories(ProcPath))
            {
                if (!int.TryParse(
                        Path.GetFileName(directory),
                        out int processId))
                {
                    continue;
                }

                try
                {
                    ProcessDto? process = ReadProcess(
                        processId,
                        totalCpuTicks,
                        sessionStatuses);

                    if (process is null)
                        continue;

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

            _cpuMonitor.CleanupInactive(activeProcessIds);
            _diskMonitor.CleanupInactive(activeProcessIds);
            _networkMonitor.CleanupInactive(activeProcessIds);
            _powerMonitor.RemoveExitedProcesses(activeProcessIds);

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
            _logger.LogError(
                ex,
                "Failed to retrieve Linux processes.");

            throw;
        }
    }

    private Dictionary<uint, string> ReadLoginSessions()
    {
        var sessions = new Dictionary<uint, string>();

        try
        {
            string output = ExecuteLoginCtl(
                "list-sessions",
                "--no-legend",
                "--no-pager");

            if (string.IsNullOrWhiteSpace(output))
                return sessions;

            foreach (string line in output.Split(
                         '\n',
                         StringSplitOptions.RemoveEmptyEntries))
            {
                string[] fields = line.Split(
                    (char[]?)null,
                    StringSplitOptions.RemoveEmptyEntries);

                if (fields.Length == 0)
                    continue;

                string loginSessionId = fields[0];

                string details = ExecuteLoginCtl(
                    "show-session",
                    loginSessionId,
                    "-p",
                    "Leader",
                    "-p",
                    "State",
                    "-p",
                    "Active");

                if (string.IsNullOrWhiteSpace(details))
                    continue;

                int leaderProcessId = -1;
                string state = "Unknown";
                bool active = false;

                foreach (string detail in details.Split('\n'))
                {
                    string property = detail.Trim();

                    if (property.StartsWith("Leader=", StringComparison.Ordinal))
                    {
                        int.TryParse(
                            property["Leader=".Length..],
                            out leaderProcessId);
                    }
                    else if (property.StartsWith("State=", StringComparison.Ordinal))
                    {
                        state = property["State=".Length..].Trim();
                    }
                    else if (property.StartsWith("Active=", StringComparison.Ordinal))
                    {
                        active = property["Active=".Length..]
                            .Trim()
                            .Equals(
                                "yes",
                                StringComparison.OrdinalIgnoreCase);
                    }
                }

                if (leaderProcessId <= 0)
                    continue;

                int linuxSessionId = GetSessionId(leaderProcessId);

                if (linuxSessionId < 0)
                    continue;

                string sessionStatus = active ||
                                       state.Equals(
                                           "active",
                                           StringComparison.OrdinalIgnoreCase)
                    ? "Active"
                    : state.ToLowerInvariant() switch
                    {
                        "online" => "Online",
                        "closing" => "Closing",
                        _ => "Unknown"
                    };

                sessions[(uint)linuxSessionId] = sessionStatus;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Unable to retrieve Linux login session statuses.");
        }

        return sessions;
    }

    private static string ExecuteLoginCtl(params string[] arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "loginctl",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo);

        if (process == null)
            return string.Empty;

        Task<string> outputTask = process.StandardOutput.ReadToEndAsync();

        if (!process.WaitForExit(3000))
        {
            process.Kill();
            return string.Empty;
        }

        string output = outputTask.GetAwaiter().GetResult();

        return process.ExitCode == 0
            ? output
            : string.Empty;
    }

    public ProcessDto GetProcessById(int processId)
    {
        try
        {
            long totalCpuTicks = _cpuMonitor.ReadTotalCpuTicks();

            Dictionary<uint, string> sessionStatuses = ReadLoginSessions();

            return ReadProcess(
                processId,
                totalCpuTicks,
                sessionStatuses)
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

    private ProcessDto? ReadProcess(
        int processId,
        long totalCpuTicks,
        Dictionary<uint, string> sessionStatuses)
    {
        string processPath = Path.Combine(
            ProcPath,
            processId.ToString(CultureInfo.InvariantCulture));

        string statContent = File.ReadAllText(
            Path.Combine(processPath, "stat"));

        string statusContent = File.ReadAllText(
            Path.Combine(processPath, "status"));

        int closingBracket = statContent.LastIndexOf(')');
        int openingBracket = statContent.IndexOf('(');

        if (openingBracket < 0 || closingBracket <= openingBracket)
            return null;

        string processName = statContent[
            (openingBracket + 1)..closingBracket];

        string[] statFields = statContent[
            (closingBracket + 1)..]
            .Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries);

        if (statFields.Length < 20)
            return null;

        string state = statFields[0];

        long userCpuTicks = ParseLong(statFields[11]);
        long systemCpuTicks = ParseLong(statFields[12]);
        long startTicks = ParseLong(statFields[19]);

        double cpuUsage = _cpuMonitor.GetCpuUsage(
            processId,
            userCpuTicks + systemCpuTicks,
            totalCpuTicks,
            startTicks);

        Dictionary<string, string> status = ParseStatus(statusContent);

        long memoryBytes = _memoryMonitor.GetMemoryUsage(
            processId,
            statusContent);

        uint uid = ReadUid(status);

        string username = Users.Value.TryGetValue(uid, out string? user)
            ? user
            : uid.ToString(CultureInfo.InvariantCulture);

        int linuxSessionId = GetSessionId(processId);

        uint? sessionId = linuxSessionId >= 0
            ? (uint)linuxSessionId
            : null;

        string sessionStatus = sessionId.HasValue &&
                               sessionStatuses.TryGetValue(
                                   sessionId.Value,
                                   out string? statusValue)
            ? statusValue
            : "Unknown";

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

        (double networkUploadBytesPerSecond,
         double networkDownloadBytesPerSecond) =
            _networkMonitor.GetNetworkUsage(processId, startTicks);

        GpuProcessReading? gpu = _gpuCache.GetProcess(processId);

        LinuxPowerMetric power = _powerMonitor.Calculate(
            processId,
            cpuUsage,
            gpu?.UsagePercent ?? 0,
            diskReadMBps,
            diskWriteMBps);

        return new ProcessDto
        {
            ProcessId = processId,
            ProcessName = processName,
            ExecutablePath = ReadExecutablePath(processId),
            MemoryUsage = memoryBytes,
            StartTime = startTime,
            Status = processStatus,
            CPU = cpuUsage,
            Memory = $"{memoryBytes / (1024.0 * 1024.0):F2} MB",
            Disk = diskReadMBps < 0 || diskWriteMBps < 0
                ? "N/A"
                : $"Read: {diskReadMBps:F2} MB/s | Write: {diskWriteMBps:F2} MB/s",
            Network =
                networkUploadBytesPerSecond < 0 ||
                networkDownloadBytesPerSecond < 0
                    ? "N/A"
                    : $"Upload: {networkUploadBytesPerSecond:F2} B/s | Download: {networkDownloadBytesPerSecond:F2} B/s",
            GPU = gpu is null ? "N/A" : $"{gpu.UsagePercent:F1}%",
            GPU_engine = gpu?.Engine ?? "N/A",
            Power_usage = power.PowerUsage,
            Power_usage_trend = power.PowerTrend,
            username = username,
            DiskReadMBps = diskReadMBps,
            DiskWriteMBps = diskWriteMBps,
            NetworkUploadBytesPerSecond = networkUploadBytesPerSecond,
            NetworkDownloadBytesPerSecond = networkDownloadBytesPerSecond,
            GPUUsagePercentage = gpu?.UsagePercent ?? -1,
            SessionId = sessionId,
            SessionStatus = sessionStatus
        };
    }

    private static string ReadExecutablePath(int processId)
    {
        try
        {
            string path = Path.Combine(
                ProcPath,
                processId.ToString(CultureInfo.InvariantCulture),
                "exe");

            return new FileInfo(path)
                .ResolveLinkTarget(true)?.FullName ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static long ReadBootTime()
    {
        string line = File.ReadLines(
                Path.Combine(ProcPath, "stat"))
            .First(x => x.StartsWith(
                "btime ",
                StringComparison.Ordinal));

        return ParseLong(
            line.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries)[1]);
    }

    private static Dictionary<string, string> ParseStatus(string content)
    {
        var result = new Dictionary<string, string>();

        foreach (string line in content.Split('\n'))
        {
            int separator = line.IndexOf(':');

            if (separator <= 0)
                continue;

            result[line[..separator].Trim()] =
                line[(separator + 1)..].Trim();
        }

        return result;
    }

    private static uint ReadUid(Dictionary<string, string> status)
    {
        if (!status.TryGetValue("Uid", out string? value))
            return 0;

        string[] uidValues = value.Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries);

        return uidValues.Length > 0 &&
               uint.TryParse(
                   uidValues[0],
                   CultureInfo.InvariantCulture,
                   out uint uid)
            ? uid
            : 0;
    }

    private static Dictionary<uint, string> ReadUsers()
    {
        var users = new Dictionary<uint, string>();

        foreach (string line in File.ReadLines("/etc/passwd"))
        {
            string[] fields = line.Split(':');

            if (fields.Length >= 3 &&
                uint.TryParse(fields[2], out uint uid))
            {
                users[uid] = fields[0];
            }
        }

        return users;
    }

    private static long ParseLong(string value)
    {
        return long.Parse(
            value,
            CultureInfo.InvariantCulture);
    }
}
