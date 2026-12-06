using System.Globalization;
using System.Text.RegularExpressions;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Gpu;

public sealed class SysfsGpuReader
{
    private static readonly Regex CardName = new(@"^card\d+$", RegexOptions.Compiled);

    private readonly string _drmRoot;
    private readonly Dictionary<string, (double MicroJoules, long Ns)> _energy = new();

    public SysfsGpuReader() : this("/sys/class/drm") { }
    public SysfsGpuReader(string drmRoot) => _drmRoot = drmRoot;

    public List<GpuDeviceReading> Read(long nowNs)
    {
        var devices = new List<GpuDeviceReading>();
        if (!Directory.Exists(_drmRoot)) return devices;

        foreach (string card in Directory.EnumerateDirectories(_drmRoot).OrderBy(c => c, StringComparer.Ordinal))
        {
            string cardName = Path.GetFileName(card);
            if (!CardName.IsMatch(cardName)) continue;

            string device = Path.Combine(card, "device");
            if (!Directory.Exists(device)) continue;

            string vendor = ReadText(Path.Combine(device, "vendor"))?.ToLowerInvariant() switch
            {
                "0x8086" => "Intel",
                "0x1002" => "AMD",
                "0x10de" => "NVIDIA",
                _ => "Unknown"
            };

            double? busy = ReadNumber(Path.Combine(device, "gpu_busy_percent"));
            (double? watts, double? limit) = ReadPower(cardName, device, nowNs);

            devices.Add(new GpuDeviceReading(cardName, vendor, $"{vendor} GPU ({cardName})", busy, watts, limit));
        }

        return devices;
    }

    private (double? Watts, double? Limit) ReadPower(string cardName, string device, long nowNs)
    {
        string hwmonRoot = Path.Combine(device, "hwmon");
        if (!Directory.Exists(hwmonRoot)) return (null, null);

        foreach (string hwmon in Directory.EnumerateDirectories(hwmonRoot))
        {
            double? microWatts = ReadNumber(Path.Combine(hwmon, "power1_average"))
                              ?? ReadNumber(Path.Combine(hwmon, "power1_input"));
            double? watts = microWatts / 1e6;

            if (watts is null && ReadNumber(Path.Combine(hwmon, "energy1_input")) is double energy)
            {
                if (_energy.TryGetValue(cardName, out var previous) && nowNs > previous.Ns)
                {
                    double joules = (energy - previous.MicroJoules) / 1e6;
                    if (joules >= 0) watts = joules / ((nowNs - previous.Ns) / 1e9);
                }
                _energy[cardName] = (energy, nowNs);
            }

            double? limit = (ReadNumber(Path.Combine(hwmon, "power1_cap"))
                          ?? ReadNumber(Path.Combine(hwmon, "power1_max"))) / 1e6;
            if (limit is <= 0) limit = null;

            if (watts is not null || limit is not null) return (watts, limit);
        }

        return (null, null);
    }

    private static string? ReadText(string path)
    {
        try { return File.ReadAllText(path).Trim(); }
        catch (IOException) { return null; }         
        catch (UnauthorizedAccessException) { return null; }
    }

    private static double? ReadNumber(string path) =>
        double.TryParse(ReadText(path), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : null;
}