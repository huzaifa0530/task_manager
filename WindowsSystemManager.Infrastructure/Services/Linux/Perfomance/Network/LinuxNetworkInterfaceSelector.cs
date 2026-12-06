namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Network;

public sealed record LinuxNetworkSelection(
    string? ActiveInterface,
    bool IsWireless,
    string? FallbackWirelessName);

public sealed class LinuxNetworkInterfaceSelector
{
    private static readonly bool FallbackToWired = true;

    private const string NetPath = "/sys/class/net";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(2);

    private readonly object _lock = new();
    private DateTime _builtAt = DateTime.MinValue;
    private LinuxNetworkSelection _cached = new(null, false, null);

    private sealed record Nic(string Name, bool Wireless, bool Up);

    public LinuxNetworkSelection Select()
    {
        lock (_lock)
        {
            if (DateTime.UtcNow - _builtAt > CacheDuration)
            {
                _cached = Compute();
                _builtAt = DateTime.UtcNow;
            }

            return _cached;
        }
    }

    private static LinuxNetworkSelection Compute()
    {
        var nics = new List<Nic>();

        try
        {
            foreach (string entry in Directory.EnumerateFileSystemEntries(NetPath).OrderBy(e => e, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(entry);

                if (name == "lo") continue;

                if (!Directory.Exists(Path.Combine(entry, "device"))) continue;

                bool wireless =
                    Directory.Exists(Path.Combine(entry, "wireless")) ||
                    Directory.Exists(Path.Combine(entry, "phy80211"));

                nics.Add(new Nic(name, wireless, IsUp(entry)));
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        Nic? wifi = nics.FirstOrDefault(n => n.Wireless && n.Up);

        if (wifi is not null)
            return new LinuxNetworkSelection(wifi.Name, true, null);

        string? firstWireless = nics.FirstOrDefault(n => n.Wireless)?.Name;

        if (FallbackToWired)
        {
            List<string> wired = nics.Where(n => !n.Wireless && n.Up).Select(n => n.Name).ToList();

            if (wired.Count > 0)
            {
                string? defaultRoute = ReadDefaultRouteInterface();
                string chosen = defaultRoute is not null && wired.Contains(defaultRoute)
                    ? defaultRoute
                    : wired[0];

                return new LinuxNetworkSelection(chosen, false, firstWireless);
            }
        }

        return new LinuxNetworkSelection(null, false, firstWireless);
    }

    private static bool IsUp(string interfacePath)
    {
        string? state = LinuxSysfs.ReadText(Path.Combine(interfacePath, "operstate"));

        if (state == "up") return true;

        return state == "unknown" &&
               LinuxSysfs.ReadText(Path.Combine(interfacePath, "carrier")) == "1";
    }

    private static string? ReadDefaultRouteInterface()
    {
        try
        {
            foreach (string line in File.ReadLines("/proc/net/route").Skip(1))
            {
                string[] f = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

                if (f.Length >= 8 && f[1] == "00000000" && f[7] == "00000000")
                    return f[0];
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return null;
    }
}