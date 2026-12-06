using System.Globalization;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Cpu;

public sealed class LinuxCpuSystemStatisticsService
{
    public uint GetProcessCount()
    {
        try
        {
            return (uint)Directory
                .EnumerateDirectories("/proc")
                .Count(d => int.TryParse(Path.GetFileName(d), out _));
        }
        catch (IOException) { return 0; }
        catch (UnauthorizedAccessException) { return 0; }
    }

    public uint GetThreadCount()
    {
        try
        {
            string[] fields = File.ReadAllText("/proc/loadavg")
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (fields.Length >= 4)
            {
                string[] parts = fields[3].Split('/');

                if (parts.Length == 2 &&
                    uint.TryParse(parts[1], NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out uint total))
                    return total;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return 0;
    }

    public uint GetHandleCount()
    {
        try
        {
            string[] fields = File.ReadAllText("/proc/sys/fs/file-nr")
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            if (fields.Length > 0 &&
                uint.TryParse(fields[0], NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out uint handles))
                return handles;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return 0;
    }

    public ulong GetUptimeSeconds()
    {
        try
        {
            string first = File.ReadAllText("/proc/uptime")
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];

            return (ulong)double.Parse(first, CultureInfo.InvariantCulture);
        }
        catch (IOException) { return 0; }
        catch (UnauthorizedAccessException) { return 0; }
    }

    public static string FormatUptime(ulong totalSeconds)
    {
        var span = TimeSpan.FromSeconds(totalSeconds);

        return $"{(int)span.TotalDays}:{span.Hours:00}:{span.Minutes:00}:{span.Seconds:00}";
    }
}