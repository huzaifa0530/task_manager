namespace WindowsSystemManager.Infrastructure.Services.Linux.Gpu;

public sealed class LinuxGpuUsageCache
{
    private volatile GpuSnapshot _snapshot = GpuSnapshot.Empty;

    public void Set(GpuSnapshot snapshot) => _snapshot = snapshot;

    public GpuSnapshot Get() => _snapshot;

    public GpuProcessReading? GetProcess(int processId)
    {
        var snapshot = _snapshot;
        if (!snapshot.Available) return null;

        if (snapshot.Processes.TryGetValue(processId, out var reading)) return reading;

        return snapshot.Known.Contains(processId) ? new GpuProcessReading(0, "N/A") : null;
    }
}