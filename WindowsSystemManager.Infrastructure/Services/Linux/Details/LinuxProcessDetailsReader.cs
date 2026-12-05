using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using WindowsSystemManager.Application.DTOs.Detail;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Details;
public sealed class LinuxProcessDetailsReader
{
    private const int ScClockTicks = 2; 

    [DllImport("libc", EntryPoint = "sysconf", SetLastError = true)]
    private static extern long Sysconf(int name);

    private readonly long _clockTicks;

    private Dictionary<(int, long), (long Ticks, long Stamp)> _previous = new();

    public LinuxProcessDetailsReader()
    {
        long ticks = Sysconf(ScClockTicks);
        _clockTicks = ticks > 0 ? ticks : 100;
    }

    public List<ProcessDetailDto> Read()
    {
        long now = Stopwatch.GetTimestamp();
        var users = ReadUsers();
        var current = new Dictionary<(int, long), (long Ticks, long Stamp)>();
        var list = new List<ProcessDetailDto>();

        foreach (string directory in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(directory), out int pid))
                continue;

            try
            {
                var dto = ReadOne(directory, pid, now, users, current);
                if (dto is not null) list.Add(dto);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        _previous = current;

        return list
            .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private ProcessDetailDto? ReadOne(
        string directory, int pid, long now,
        Dictionary<uint, string> users,
        Dictionary<(int, long), (long Ticks, long Stamp)> current)
    {
        string stat = File.ReadAllText(Path.Combine(directory, "stat"));

        int open = stat.IndexOf('(');
        int close = stat.LastIndexOf(')');
        if (open < 0 || close <= open) return null;

        string comm = stat[(open + 1)..close];
        string[] fields = stat[(close + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length < 20) return null;

        long cpuTicks = long.Parse(fields[11], CultureInfo.InvariantCulture)
                      + long.Parse(fields[12], CultureInfo.InvariantCulture);
        long startTicks = long.Parse(fields[19], CultureInfo.InvariantCulture);

        var key = (pid, startTicks);
        double cpu = 0;

        if (_previous.TryGetValue(key, out var previous))
        {
            double elapsed = (now - previous.Stamp) / (double)Stopwatch.Frequency;
            if (elapsed > 0)
            {
                cpu = (cpuTicks - previous.Ticks) / (double)_clockTicks
                      / elapsed / Environment.ProcessorCount * 100.0;
            }
        }
        current[key] = (cpuTicks, now);
        cpu = Math.Clamp(cpu, 0, 100);

        string userName = "";
        long privateKb = 0;

        foreach (string line in File.ReadLines(Path.Combine(directory, "status")))
        {
            if (line.StartsWith("Uid:", StringComparison.Ordinal))
            {
                string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 2 && uint.TryParse(parts[2], out uint uid))
                    userName = users.TryGetValue(uid, out var n) ? n : uid.ToString(CultureInfo.InvariantCulture);
            }
            else if (line.StartsWith("RssAnon:", StringComparison.Ordinal))
            {
                string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 1) long.TryParse(parts[1], out privateKb);
            }
        }

        return new ProcessDetailDto
        {
            Name = ResolveName(directory, comm),
            ProcessId = pid,
            Status = fields[0] switch
            {
                "T" or "t" => "Suspended",
                "Z" => "Zombie",
                "X" => "Dead",
                _ => "Running" 
            },
            UserName = userName,
            CpuPercent = ((int)Math.Round(cpu)).ToString("00", CultureInfo.InvariantCulture),
            MemoryKB = privateKb.ToString("N0", CultureInfo.InvariantCulture) + " K",
            UacVirtualization = "" 
        };
    }
    private static string ResolveName(string directory, string comm)
    {
        if (comm.Length < 15) return comm;

        try
        {
            string commandLine = File.ReadAllText(Path.Combine(directory, "cmdline"));
            string first = commandLine.Split('\0')[0];
            string fileName = Path.GetFileName(first);

            return fileName.StartsWith(comm, StringComparison.Ordinal) ? fileName : comm;
        }
        catch (IOException) { return comm; }
        catch (UnauthorizedAccessException) { return comm; }
    }

    private static Dictionary<uint, string> ReadUsers()
    {
        var users = new Dictionary<uint, string>();

        try
        {
            foreach (string line in File.ReadLines("/etc/passwd"))
            {
                string[] parts = line.Split(':');
                if (parts.Length >= 3 && uint.TryParse(parts[2], out uint uid))
                    users.TryAdd(uid, parts[0]);
            }
        }
        catch (IOException) { }

        return users;
    }
}