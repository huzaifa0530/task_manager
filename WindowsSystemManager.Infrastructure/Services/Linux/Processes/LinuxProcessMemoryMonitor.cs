
using System.Globalization;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Processes;

public sealed class LinuxProcessMemoryMonitor
{
    public long GetMemoryUsage(int processId, string statusContent)
    {
        string smapsRollupPath = Path.Combine(
            "/proc",
            processId.ToString(CultureInfo.InvariantCulture),
            "smaps_rollup");

        try
        {
            long privateBytes = 0;

            foreach (string line in File.ReadLines(smapsRollupPath))
            {
                int separator = line.IndexOf(':');

                if (separator <= 0)
                    continue;

                string key = line[..separator];

                if (key is not ("Private_Clean" or "Private_Dirty"))
                    continue;

                string[] values = line[(separator + 1)..]
                    .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

                if (values.Length == 0 ||
                    !long.TryParse(
                        values[0],
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out long kilobytes))
                    continue;

                privateBytes += kilobytes * 1024;
            }

            if (privateBytes > 0)
                return privateBytes;
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return ReadResidentMemory(statusContent);
    }

    private static long ReadResidentMemory(string statusContent)
    {
        foreach (string line in statusContent.Split('\n'))
        {
            if (!line.StartsWith("VmRSS:", StringComparison.Ordinal))
                continue;

            string[] values = line["VmRSS:".Length..]
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            if (values.Length == 0 ||
                !long.TryParse(
                    values[0],
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out long kilobytes))
                return 0;

            return kilobytes * 1024;
        }

        return 0;
    }
}
