namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Disk;

public sealed record LinuxDiskHardwareInfo(
    int DiskNumber,
    string DeviceName,
    string DisplayName,
    string Model,
    string Type,
    double CapacityGB,
    double FormattedGB,
    List<string> MountPoints,
    bool IsSystemDisk,
    bool HasPageFile);

public sealed class LinuxDiskHardwareInfoService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(10);
    private const double BytesPerGb = 1024.0 * 1024.0 * 1024.0;

    private readonly object _lock = new();
    private DateTime _builtAt = DateTime.MinValue;
    private IReadOnlyList<LinuxDiskHardwareInfo> _cached = Array.Empty<LinuxDiskHardwareInfo>();

    private sealed record MountEntry(string Source, string MountPoint);

    public IReadOnlyList<LinuxDiskHardwareInfo> GetDisks()
    {
        lock (_lock)
        {
            if (DateTime.UtcNow - _builtAt > CacheDuration)
            {
                _cached = Build();
                _builtAt = DateTime.UtcNow;
            }

            return _cached;
        }
    }

    private static List<LinuxDiskHardwareInfo> Build()
    {
        List<string> names;

        try
        {
            names = Directory.EnumerateDirectories("/sys/block")
                .Select(p => Path.GetFileName(p))
                .Where(LinuxDiskStatsReader.IsMonitoredDisk)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToList();
        }
        catch (IOException) { return new(); }
        catch (UnauthorizedAccessException) { return new(); }

        List<MountEntry> mounts = ReadMounts();

        var mountPoints = names.ToDictionary(n => n, _ => new List<string>());
        var formatted = names.ToDictionary(n => n, _ => 0L);
        var system = new HashSet<string>();
        var swap = new HashSet<string>();
        var countedSources = new HashSet<string>();

        foreach (MountEntry mount in mounts)
        {
            if (!mount.Source.StartsWith("/dev/", StringComparison.Ordinal))
                continue;

            List<string> disks = ResolveDisks(ResolveDeviceName(mount.Source))
                .Where(mountPoints.ContainsKey)
                .Distinct()
                .ToList();

            foreach (string disk in disks)
            {
                if (!mountPoints[disk].Contains(mount.MountPoint))
                    mountPoints[disk].Add(mount.MountPoint);

                if (mount.MountPoint == "/")
                    system.Add(disk);
            }

            if (disks.Count > 0 && countedSources.Add(mount.Source))
                formatted[disks[0]] += GetTotalSize(mount.MountPoint);
        }

        foreach (string swapPath in ReadSwapPaths())
        {
            string? source = null;

            if (swapPath.StartsWith("/dev/", StringComparison.Ordinal))
            {
                source = swapPath;
            }
            else
            {
                MountEntry? owner = mounts
                    .Where(m => swapPath == m.MountPoint ||
                                swapPath.StartsWith(m.MountPoint.TrimEnd('/') + "/", StringComparison.Ordinal))
                    .OrderByDescending(m => m.MountPoint.Length)
                    .FirstOrDefault();

                if (owner is not null && owner.Source.StartsWith("/dev/", StringComparison.Ordinal))
                    source = owner.Source;
            }

            if (source is null) continue;

            foreach (string disk in ResolveDisks(ResolveDeviceName(source)))
                swap.Add(disk);
        }

        var result = new List<LinuxDiskHardwareInfo>();

        for (int i = 0; i < names.Count; i++)
        {
            string n = names[i];
            string basePath = Path.Combine("/sys/block", n);

            double capacityGb = long.TryParse(ReadText(Path.Combine(basePath, "size")), out long sectors)
                ? sectors * 512.0 / BytesPerGb
                : 0;

            string model = ReadText(Path.Combine(basePath, "device", "model"));
            string rotational = ReadText(Path.Combine(basePath, "queue", "rotational"));

            result.Add(new LinuxDiskHardwareInfo(
                i,
                n,
                $"Disk {i} ({n})",
                model.Length > 0 ? model : n,
                rotational == "1" ? "HDD" : "SSD",
                capacityGb,
                formatted[n] / BytesPerGb,
                mountPoints[n],
                system.Contains(n),
                swap.Contains(n)));
        }

        return result;
    }

    private static List<string> ResolveDisks(string name, int depth = 0)
    {
        var result = new List<string>();

        if (depth > 5 || string.IsNullOrEmpty(name))
            return result;

        try
        {
            string slaves = $"/sys/class/block/{name}/slaves";

            if (Directory.Exists(slaves))
            {
                foreach (string entry in Directory.EnumerateFileSystemEntries(slaves))
                    result.AddRange(ResolveDisks(Path.GetFileName(entry), depth + 1));

                if (result.Count > 0)
                    return result;
            }

            if (LinuxDiskStatsReader.IsMonitoredDisk(name))
            {
                result.Add(name);
                return result;
            }

            FileSystemInfo? target = new DirectoryInfo($"/sys/class/block/{name}").ResolveLinkTarget(true);
            string? parent = target is null
                ? null
                : Path.GetFileName(Path.GetDirectoryName(target.FullName));

            if (parent is not null && LinuxDiskStatsReader.IsMonitoredDisk(parent))
                result.Add(parent);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return result;
    }

    // /dev/mapper/x and /dev/disk/by-uuid/x are symlinks to /dev/dm-N, /dev/sdXN, ...
    private static string ResolveDeviceName(string source)
    {
        try
        {
            string full = new FileInfo(source).ResolveLinkTarget(true)?.FullName ?? source;
            return Path.GetFileName(full);
        }
        catch (IOException) { return Path.GetFileName(source); }
        catch (UnauthorizedAccessException) { return Path.GetFileName(source); }
    }

    private static List<MountEntry> ReadMounts()
    {
        var list = new List<MountEntry>();

        try
        {
            foreach (string line in File.ReadLines("/proc/mounts"))
            {
                string[] f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

                if (f.Length >= 2)
                    list.Add(new MountEntry(Unescape(f[0]), Unescape(f[1])));
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return list;
    }

    private static List<string> ReadSwapPaths()
    {
        var list = new List<string>();

        try
        {
            foreach (string line in File.ReadLines("/proc/swaps").Skip(1))
            {
                string[] f = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

                if (f.Length > 0)
                    list.Add(Unescape(f[0]));
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return list;
    }

    private static long GetTotalSize(string mountPoint)
    {
        try { return new DriveInfo(mountPoint).TotalSize; }
        catch (IOException) { return 0; }
        catch (UnauthorizedAccessException) { return 0; }
        catch (ArgumentException) { return 0; }
    }

    private static string Unescape(string v) =>
        v.Replace("\\040", " ").Replace("\\011", "\t").Replace("\\012", "\n").Replace("\\134", "\\");

    private static string ReadText(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path).Trim() : string.Empty; }
        catch (IOException) { return string.Empty; }
        catch (UnauthorizedAccessException) { return string.Empty; }
    }
}