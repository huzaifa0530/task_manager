namespace WindowsSystemManager.Infrastructure.Services.Linux.Gpu;

public sealed record GpuProcessReading(double UsagePercent, string Engine);

public sealed record GpuDeviceReading(
    string Id, string Vendor, string Name,
    double? BusyPercent, double? PowerWatts, double? PowerLimitWatts);

public sealed record GpuDeviceInfo(
    string Id, string Vendor, string Name,
    double? BusyPercent, double? PowerWatts, double? PowerLimitWatts,
    string PowerUsage, string PowerTrend);

public sealed class GpuSnapshot
{
    public static readonly GpuSnapshot Empty =
        new(false, new Dictionary<int, GpuProcessReading>(), new HashSet<int>(), Array.Empty<GpuDeviceInfo>());

    public GpuSnapshot(
        bool available,
        IReadOnlyDictionary<int, GpuProcessReading> processes,
        IReadOnlySet<int> known,
        IReadOnlyList<GpuDeviceInfo> devices)
    {
        Available = available;
        Processes = processes;
        Known = known;
        Devices = devices;
    }

    public bool Available { get; }
    public IReadOnlyDictionary<int, GpuProcessReading> Processes { get; }
    public IReadOnlySet<int> Known { get; }
    public IReadOnlyList<GpuDeviceInfo> Devices { get; }
}

public static class GpuPowerLevels
{
    public static string FromPercentOfLimit(double percent) => percent switch
    {
        < 5 => "Very low",
        < 15 => "Low",
        < 35 => "Moderate",
        < 65 => "High",
        _ => "Very high"
    };
}