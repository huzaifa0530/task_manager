using System.Globalization;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Disk;

public sealed record LinuxDiskStats(
    string Name,
    long ReadsCompleted,
    long SectorsRead,
    long ReadTimeMs,
    long WritesCompleted,
    long SectorsWritten,
    long WriteTimeMs,
    long IoTimeMs);

public sealed class LinuxDiskStatsReader
{
    private static readonly string[] IgnoredPrefixes =
        { "loop", "ram", "zram", "dm-", "md", "sr", "fd", "nbd" };

    public static bool IsMonitoredDisk(string name) =>
        !IgnoredPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal)) &&
        Directory.Exists(Path.Combine("/sys/block", name));

    public List<LinuxDiskStats> Read()
    {
        var result = new List<LinuxDiskStats>();

        foreach (string line in File.ReadLines("/proc/diskstats"))
        {
            string[] f = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            if (f.Length < 14 || !IsMonitoredDisk(f[2]))
                continue;

            result.Add(new LinuxDiskStats(
                f[2],
                P(f[3]),   
                P(f[5]),   
                P(f[6]),   
                P(f[7]),   
                P(f[9]),  
                P(f[10]),  
                P(f[12])));
        }

        return result;
    }

    private static long P(string v) => long.Parse(v, CultureInfo.InvariantCulture);
}