using System.Globalization;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Cpu;

public sealed record LinuxCpuHardwareInfo(
    string ProcessorName,
    double BaseSpeedGHz,
    int Sockets,
    int Cores,
    int LogicalProcessors,
    bool VirtualizationEnabled,
    long L1CacheKB,
    long L2CacheKB,
    long L3CacheKB);

public sealed class LinuxCpuHardwareInfoService
{
    private const string CpuInfoPath = "/proc/cpuinfo";
    private const string CpuSysfsPath = "/sys/devices/system/cpu";

    private readonly Lazy<LinuxCpuHardwareInfo> _info = new(ReadStaticInfo);

    public LinuxCpuHardwareInfo GetInfo() => _info.Value;

    public double GetCurrentSpeedGHz()
    {
        try
        {
            var khz = new List<double>();

            foreach (string dir in Directory.EnumerateDirectories(CpuSysfsPath, "cpu*"))
            {
                string file = Path.Combine(dir, "cpufreq", "scaling_cur_freq");

                if (TryReadDouble(file, out double value))
                    khz.Add(value);
            }

            if (khz.Count > 0)
                return khz.Average() / 1_000_000.0;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        try
        {
            var mhz = ReadCpuInfoValues("cpu MHz");

            if (mhz.Count > 0)
                return mhz.Average() / 1000.0;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return 0;
    }

    private static LinuxCpuHardwareInfo ReadStaticInfo()
    {
        string name = "Unknown";
        int logical = 0;
        bool virtualization = false;

        var physicalIds = new HashSet<string>();
        var coreKeys = new HashSet<string>();
        string currentPhysical = "0";

        try
        {
            foreach (string line in File.ReadLines(CpuInfoPath))
            {
                int sep = line.IndexOf(':');
                if (sep <= 0) continue;

                string key = line[..sep].Trim();
                string value = line[(sep + 1)..].Trim();

                switch (key)
                {
                    case "processor":
                        logical++;
                        break;
                    case "model name" when name == "Unknown":
                    case "Model" when name == "Unknown":
                    case "Hardware" when name == "Unknown":
                        name = value;
                        break;
                    case "physical id":
                        currentPhysical = value;
                        physicalIds.Add(value);
                        break;
                    case "core id":
                        coreKeys.Add($"{currentPhysical}:{value}");
                        break;
                    case "flags" or "Features":
                        var flags = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                        if (flags.Contains("vmx") || flags.Contains("svm"))
                            virtualization = true;
                        break;
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        if (logical == 0)
            logical = Environment.ProcessorCount;

        int sockets = Math.Max(1, physicalIds.Count);
        int cores = coreKeys.Count > 0 ? coreKeys.Count : logical;

        (long l1, long l2, long l3) = ReadCacheSizes();

        return new LinuxCpuHardwareInfo(
            name,
            ReadBaseSpeedGHz(),
            sockets,
            cores,
            logical,
            virtualization,
            l1,
            l2,
            l3);
    }

    private static double ReadBaseSpeedGHz()
    {
        string[] candidates =
        {
            Path.Combine(CpuSysfsPath, "cpu0", "cpufreq", "base_frequency"),
            Path.Combine(CpuSysfsPath, "cpu0", "cpufreq", "cpuinfo_max_freq")
        };

        foreach (string file in candidates)
        {
            if (TryReadDouble(file, out double khz) && khz > 0)
                return khz / 1_000_000.0;
        }

        try
        {
            var mhz = ReadCpuInfoValues("cpu MHz");
            if (mhz.Count > 0)
                return mhz.Max() / 1000.0;
        }
        catch (IOException) { }

        return 0;
    }

    private static (long L1, long L2, long L3) ReadCacheSizes()
    {
        long l1 = 0, l2 = 0, l3 = 0;
        var seen = new HashSet<string>();

        try
        {
            foreach (string cpuDir in Directory.EnumerateDirectories(CpuSysfsPath, "cpu*"))
            {
                string cacheDir = Path.Combine(cpuDir, "cache");
                if (!Directory.Exists(cacheDir)) continue;

                foreach (string index in Directory.EnumerateDirectories(cacheDir, "index*"))
                {
                    string level = ReadText(Path.Combine(index, "level"));
                    string type = ReadText(Path.Combine(index, "type"));
                    string shared = ReadText(Path.Combine(index, "shared_cpu_list"));
                    string size = ReadText(Path.Combine(index, "size"));

                    if (type == "Instruction" || type == "Data" || type == "Unified")
                    {
                        if (!seen.Add($"{level}|{type}|{shared}"))
                            continue;

                        long kb = ParseCacheKb(size);

                        switch (level)
                        {
                            case "1": l1 += kb; break;
                            case "2": l2 += kb; break;
                            case "3": l3 += kb; break;
                        }
                    }
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return (l1, l2, l3);
    }

    private static long ParseCacheKb(string size)
    {
        if (string.IsNullOrWhiteSpace(size)) return 0;

        size = size.Trim();
        char unit = size[^1];
        string number = char.IsDigit(unit) ? size : size[..^1];

        if (!long.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out long value))
            return 0;

        return unit switch
        {
            'M' or 'm' => value * 1024,
            'G' or 'g' => value * 1024 * 1024,
            _ => value 
        };
    }

    private static List<double> ReadCpuInfoValues(string wantedKey)
    {
        var result = new List<double>();

        foreach (string line in File.ReadLines(CpuInfoPath))
        {
            int sep = line.IndexOf(':');
            if (sep <= 0) continue;

            if (line[..sep].Trim() != wantedKey) continue;

            if (double.TryParse(line[(sep + 1)..].Trim(),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                result.Add(v);
        }

        return result;
    }

    private static string ReadText(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path).Trim() : string.Empty; }
        catch (IOException) { return string.Empty; }
        catch (UnauthorizedAccessException) { return string.Empty; }
    }

    private static bool TryReadDouble(string path, out double value)
    {
        value = 0;
        string text = ReadText(path);

        return text.Length > 0 &&
               double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}