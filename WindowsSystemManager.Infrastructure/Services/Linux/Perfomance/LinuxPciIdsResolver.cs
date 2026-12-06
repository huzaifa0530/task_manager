using System.Collections.Concurrent;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance;

public sealed class LinuxPciIdsResolver
{
    private static readonly string[] Paths =
    {
        "/usr/share/hwdata/pci.ids",
        "/usr/share/misc/pci.ids",
        "/var/lib/pciutils/pci.ids",
        "/usr/share/pci.ids"
    };

    private readonly ConcurrentDictionary<string, (string? Vendor, string? Device)> _cache = new();

    public (string? Vendor, string? Device) Lookup(string? vendorHex, string? deviceHex)
    {
        string vendor = Normalize(vendorHex);
        string device = Normalize(deviceHex);

        if (vendor.Length == 0)
            return (null, null);

        return _cache.GetOrAdd($"{vendor}:{device}", _ => Find(vendor, device));
    }

    private static string Normalize(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return string.Empty;

        hex = hex.Trim();
        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            hex = hex[2..];

        return hex.ToLowerInvariant().PadLeft(4, '0');
    }

    private static (string? Vendor, string? Device) Find(string vendor, string device)
    {
        string? path = Paths.FirstOrDefault(File.Exists);
        if (path is null) return (null, null);

        string vendorPrefix = vendor + "  ";
        string devicePrefix = "\t" + device + "  ";

        string? vendorName = null;
        string? deviceName = null;
        bool inVendor = false;

        try
        {
            foreach (string line in File.ReadLines(path))
            {
                if (line.Length == 0 || line[0] == '#') continue;

                if (line[0] != '\t')
                {
                    if (inVendor) break;            
                    if (line.StartsWith("C ", StringComparison.Ordinal)) break;

                    if (line.StartsWith(vendorPrefix, StringComparison.Ordinal))
                    {
                        inVendor = true;
                        vendorName = line[vendorPrefix.Length..].Trim();
                        if (device.Length == 0) break;
                    }

                    continue;
                }

                if (inVendor && line.StartsWith(devicePrefix, StringComparison.Ordinal))
                {
                    deviceName = line[devicePrefix.Length..].Trim();
                    break;
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return (vendorName, deviceName);
    }
}