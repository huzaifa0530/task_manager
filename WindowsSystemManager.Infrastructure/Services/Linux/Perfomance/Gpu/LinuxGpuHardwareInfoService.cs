using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using WindowsSystemManager.Infrastructure.Services.Linux.Gpu;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Gpu;

public sealed record LinuxGpuHardwareInfo(
    string Name,
    string DriverVersion,
    string DriverDate,
    string PhysicalLocation,
    long? DedicatedMemoryTotal,
    long? SharedMemoryTotal,
    string Vendor,
    string? DevicePath,
    int? NvmlIndex)
{
    public static LinuxGpuHardwareInfo Unavailable { get; } =
        new("Unknown", "Unknown", "Unknown", "Unavailable", null, null, "Unknown", null, null);
}

public sealed class LinuxGpuHardwareInfoService
{
    private const string DrmRoot = "/sys/class/drm";

    private static readonly Regex CardName = new(@"^card\d+$", RegexOptions.Compiled);
    private static readonly Regex PciAddress = new(
        @"^[0-9a-fA-F]{4}:([0-9a-fA-F]{2}):([0-9a-fA-F]{2})\.([0-7])$", RegexOptions.Compiled);
    private static readonly Regex NvrmDate = new(
        @"[A-Z][a-z]{2}\s+[A-Z][a-z]{2}\s+\d{1,2}\s+\d{2}:\d{2}:\d{2}\s+\S+\s+\d{4}", RegexOptions.Compiled);

    private readonly LinuxGpuUsageCache _usage;
    private readonly LinuxNvmlPerformanceReader _nvml;
    private readonly LinuxPciIdsResolver _pciIds;
    private readonly ConcurrentDictionary<string, LinuxGpuHardwareInfo> _cache = new();

    public LinuxGpuHardwareInfoService(
        LinuxGpuUsageCache usage,
        LinuxNvmlPerformanceReader nvml,
        LinuxPciIdsResolver pciIds)
    {
        _usage = usage;
        _nvml = nvml;
        _pciIds = pciIds;
    }

    /// <summary>
    /// </summary>
    public GpuDeviceInfo? SelectPrimary()
    {
        IReadOnlyList<GpuDeviceInfo> devices = _usage.Get().Devices;

        if (devices.Count == 0)
            return null;

        return devices
            .OrderByDescending(d => d.BusyPercent.HasValue)
            .ThenBy(d => VendorRank(d.Vendor))
            .ThenBy(d => d.Id, StringComparer.Ordinal)
            .First();
    }

    public LinuxGpuHardwareInfo GetHardware(GpuDeviceInfo? device) =>
        device is null
            ? LinuxGpuHardwareInfo.Unavailable
            : _cache.GetOrAdd(device.Id, _ => Build(device));

    private LinuxGpuHardwareInfo Build(GpuDeviceInfo device)
    {
        int? nvmlIndex = ParseNvmlIndex(device.Id);
        string? devicePath = ResolveDevicePath(device, nvmlIndex);

        string? vendorId = devicePath is null ? null : LinuxSysfs.ReadText(Path.Combine(devicePath, "vendor"));
        string? deviceId = devicePath is null ? null : LinuxSysfs.ReadText(Path.Combine(devicePath, "device"));
        string? module = devicePath is null ? null : LinuxSysfs.ResolveLinkName(Path.Combine(devicePath, "driver"));

        (string version, string date) = ResolveDriver(device.Vendor, module);
        (long? dedicated, long? shared) = ResolveTotals(device.Vendor, devicePath, nvmlIndex);

        return new LinuxGpuHardwareInfo(
            ResolveName(device, vendorId, deviceId),
            version,
            date,
            ResolveLocation(devicePath),
            dedicated,
            shared,
            device.Vendor,
            devicePath,
            nvmlIndex);
    }

    private string ResolveName(GpuDeviceInfo device, string? vendorId, string? deviceId)
    {
        if (device.Id.StartsWith("nvidia", StringComparison.Ordinal))
            return device.Name;

        (string? vendor, string? name) = _pciIds.Lookup(vendorId, deviceId);

        if (name is null)
            return device.Name;

        Match bracket = Regex.Match(name, @"\[([^\]]+)\]\s*$");
        string marketing = bracket.Success ? bracket.Groups[1].Value : name;
        string prefix = device.Vendor != "Unknown" ? device.Vendor : (vendor ?? string.Empty);

        return $"{prefix} {marketing}".Trim();
    }

    private (string Version, string Date) ResolveDriver(string vendor, string? module)
    {
        if (vendor == "NVIDIA")
        {
            string? version = _nvml.GetDriverVersion()
                ?? LinuxSysfs.ReadText("/sys/module/nvidia/version");

            if (version is not null)
                return (version, ReadNvidiaDriverDate());
        }

        string kernel = LinuxSysfs.ReadText("/proc/sys/kernel/osrelease") ?? "unknown";

        if (module is null)
            return ($"Linux kernel {kernel}", "Unavailable");

        string? moduleVersion = LinuxSysfs.ReadText($"/sys/module/{module}/version");

        return (moduleVersion is not null
            ? $"{module} {moduleVersion}"
            : $"{module} (kernel {kernel})",
            "Unavailable");
    }

    private static string ReadNvidiaDriverDate()
    {
        string? text = LinuxSysfs.ReadText("/proc/driver/nvidia/version");
        if (text is null) return "Unavailable";

        Match match = NvrmDate.Match(text);
        if (!match.Success) return "Unavailable";

        string normalized = Regex.Replace(match.Value, @"\s+", " ");

        return DateTime.TryParseExact(
            normalized,
            "ddd MMM d HH:mm:ss 'UTC' yyyy",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out DateTime parsed)
            ? parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : normalized;
    }

    private static string ResolveLocation(string? devicePath)
    {
        string? address = devicePath is null ? null : LinuxSysfs.ResolveLinkName(devicePath);
        Match match = address is null ? Match.Empty : PciAddress.Match(address);

        if (!match.Success)
            return "Unavailable";

        int bus = Convert.ToInt32(match.Groups[1].Value, 16);
        int dev = Convert.ToInt32(match.Groups[2].Value, 16);
        int fn = Convert.ToInt32(match.Groups[3].Value, 16);

        return $"PCI bus {bus}, device {dev}, function {fn}";
    }

    private (long? Dedicated, long? Shared) ResolveTotals(string vendor, string? devicePath, int? nvmlIndex)
    {
        if (nvmlIndex is int index)
        {
            var memory = _nvml.GetMemory(index);

            if (memory.HasValue) ;
        }

        if (devicePath is not null)
        {
            long? vram = LinuxSysfs.ReadLong(Path.Combine(devicePath, "mem_info_vram_total"));
            long? gtt = LinuxSysfs.ReadLong(Path.Combine(devicePath, "mem_info_gtt_total"));

            if (vram.HasValue || gtt.HasValue)
                return (vram, gtt);
        }

        if (vendor == "Intel")
            return (0, ReadSystemMemoryBytes() / 2);

        return (null, null);
    }

    private static string? ResolveDevicePath(GpuDeviceInfo device, int? nvmlIndex)
    {
        if (CardName.IsMatch(device.Id))
        {
            string path = $"{DrmRoot}/{device.Id}/device";
            return Directory.Exists(path) ? path : null;
        }

        if (nvmlIndex is null || !Directory.Exists(DrmRoot))
            return null;

        try
        {
            var nvidiaCards = new List<string>();

            foreach (string entry in Directory.EnumerateFileSystemEntries(DrmRoot))
            {
                string name = Path.GetFileName(entry);
                if (!CardName.IsMatch(name)) continue;

                string path = $"{DrmRoot}/{name}/device";
                string? vendor = LinuxSysfs.ReadText(Path.Combine(path, "vendor"));

                if (string.Equals(vendor, "0x10de", StringComparison.OrdinalIgnoreCase))
                    nvidiaCards.Add(name);
            }

            nvidiaCards.Sort((a, b) => int.Parse(a[4..], CultureInfo.InvariantCulture)
                .CompareTo(int.Parse(b[4..], CultureInfo.InvariantCulture)));

            return nvmlIndex.Value < nvidiaCards.Count
                ? $"{DrmRoot}/{nvidiaCards[nvmlIndex.Value]}/device"
                : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private static int? ParseNvmlIndex(string id) =>
        id.StartsWith("nvidia", StringComparison.Ordinal) &&
        int.TryParse(id.AsSpan(6), NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)
            ? index
            : null;

    private static int VendorRank(string vendor) => vendor switch
    {
        "NVIDIA" => 0,
        "AMD" => 1,
        "Intel" => 2,
        _ => 3
    };

    private static long ReadSystemMemoryBytes()
    {
        try
        {
            foreach (string line in File.ReadLines("/proc/meminfo"))
            {
                if (!line.StartsWith("MemTotal:", StringComparison.Ordinal)) continue;

                string[] fields = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

                if (fields.Length >= 2 &&
                    long.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long kb))
                    return kb * 1024;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return 0;
    }
}