using System.Globalization;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Processes;

public sealed class LinuxProcessMemoryMonitor
{
    public long GetMemoryUsage(int processId, string statusContent)
    {
        long anon = ReadStatusKilobytes(statusContent, "RssAnon:");
        if (anon >= 0)
            return anon * 1024;

        long rss = ReadStatusKilobytes(statusContent, "VmRSS:");
        return rss > 0 ? rss * 1024 : 0;
    }

    private static long ReadStatusKilobytes(string statusContent, string key)
    {
        foreach (string line in statusContent.Split('\n'))
        {
            if (!line.StartsWith(key, StringComparison.Ordinal))
                continue;

            string[] values = line[key.Length..]
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            return values.Length > 0 &&
                   long.TryParse(values[0], NumberStyles.Integer,
                                 CultureInfo.InvariantCulture, out long kb)
                ? kb
                : -1;
        }

        return -1;
    }
}