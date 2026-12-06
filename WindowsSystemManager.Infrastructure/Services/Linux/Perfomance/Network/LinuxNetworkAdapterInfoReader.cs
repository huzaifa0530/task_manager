using System.Collections.Concurrent;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Network;

public sealed record LinuxNetworkAdapterInfo(string Name, string Model, string? IPv4, string? IPv6);

public sealed class LinuxNetworkAdapterInfoReader
{
    private static readonly TimeSpan AddressCacheDuration = TimeSpan.FromSeconds(5);

    private readonly LinuxPciIdsResolver _pciIds;
    private readonly ConcurrentDictionary<string, string> _models = new();
    private readonly ConcurrentDictionary<string, (DateTime At, string? V4, string? V6)> _addresses = new();

    public LinuxNetworkAdapterInfoReader(LinuxPciIdsResolver pciIds) => _pciIds = pciIds;

    public LinuxNetworkAdapterInfo Get(string name)
    {
        string model = _models.GetOrAdd(name, ReadModel);
        (string? v4, string? v6) = GetAddresses(name);

        return new LinuxNetworkAdapterInfo(name, model, v4, v6);
    }

    private string ReadModel(string name)
    {
        string device = $"/sys/class/net/{name}/device";

        // PCI adapter
        (string? vendor, string? deviceName) = _pciIds.Lookup(
            LinuxSysfs.ReadText(Path.Combine(device, "vendor")),
            LinuxSysfs.ReadText(Path.Combine(device, "device")));

        if (deviceName is not null)
            return $"{CleanVendor(vendor)} {deviceName}".Trim();

        string? target = LinuxSysfs.ResolveLinkPath(device);
        string? parent = target is null ? null : Path.GetDirectoryName(target);

        if (parent is not null)
        {
            string? product = LinuxSysfs.ReadText(Path.Combine(parent, "product"));
            string? maker = LinuxSysfs.ReadText(Path.Combine(parent, "manufacturer"));

            if (!string.IsNullOrWhiteSpace(product))
                return $"{maker} {product}".Trim();
        }

        return LinuxSysfs.ResolveLinkName(Path.Combine(device, "driver")) ?? name;
    }

    private (string? V4, string? V6) GetAddresses(string name)
    {
        if (_addresses.TryGetValue(name, out var cached) &&
            DateTime.UtcNow - cached.At < AddressCacheDuration)
            return (cached.V4, cached.V6);

        string? v4 = null;
        string? v6 = null;

        try
        {
            NetworkInterface? nic = NetworkInterface
                .GetAllNetworkInterfaces()
                .FirstOrDefault(n => n.Name == name);

            if (nic is not null)
            {
                var addresses = nic.GetIPProperties().UnicastAddresses.Select(a => a.Address).ToList();

                v4 = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)?.ToString();

                v6 = (addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetworkV6 && !a.IsIPv6LinkLocal)
                      ?? addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetworkV6))
                    ?.ToString();
            }
        }
        catch (NetworkInformationException) { }

        _addresses[name] = (DateTime.UtcNow, v4, v6);
        return (v4, v6);
    }

    private static string CleanVendor(string? vendor)
    {
        if (string.IsNullOrWhiteSpace(vendor)) return string.Empty;

        string v = Regex.Replace(vendor, @"\s*\[.*?\]", string.Empty);
        v = Regex.Replace(
            v,
            @",?\s+(Corporation|Corp\.?|Inc\.?|Co\.?|Ltd\.?|Limited|GmbH)\b\.?",
            string.Empty,
            RegexOptions.IgnoreCase);

        return v.Trim().TrimEnd(',');
    }
}