using System.Globalization;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Memory;

public sealed record LinuxMemorySnapshot(
    long TotalKb,
    long AvailableKb,
    long BuffersKb,
    long CachedKb,
    long ReclaimableSlabKb,
    long UnreclaimableSlabKb,
    long CommittedKb,
    long CommitLimitKb,
    long CompressedBytes);

public sealed class LinuxMemoryInfoReader
{
    public LinuxMemorySnapshot Read()
    {
        var values = new Dictionary<string, long>(StringComparer.Ordinal);

        foreach (string line in File.ReadLines("/proc/meminfo"))
        {
            int sep = line.IndexOf(':');
            if (sep <= 0) continue;

            string[] parts = line[(sep + 1)..]
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0 ||
                !long.TryParse(parts[0], NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out long value))
                continue;

            values[line[..sep]] = value;
        }

        long Get(string key) => values.TryGetValue(key, out long v) ? v : 0;

        long available = values.TryGetValue("MemAvailable", out long a)
            ? a
            : Get("MemFree") + Get("Buffers") + Get("Cached");

        return new LinuxMemorySnapshot(
            Get("MemTotal"),
            available,
            Get("Buffers"),
            Get("Cached"),
            Get("SReclaimable"),
            Get("SUnreclaim"),
            Get("Committed_AS"),
            Get("CommitLimit"),
            Get("Zswap") * 1024 + ReadZramBytes());
    }

    private static long ReadZramBytes()
    {
        long total = 0;

        try
        {
            foreach (string dir in Directory.EnumerateDirectories("/sys/block", "zram*"))
            {
                string file = Path.Combine(dir, "mem_used_total");

                if (File.Exists(file) &&
                    long.TryParse(File.ReadAllText(file).Trim(), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out long bytes))
                    total += bytes;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return total;
    }
}