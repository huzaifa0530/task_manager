using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Memory;

public sealed class LinuxMemoryPerformanceService : IMemoryPerformanceService
{
    private const double BytesPerGb = 1024.0 * 1024.0 * 1024.0;

    private readonly LinuxMemoryInfoReader _reader;
    private readonly LinuxMemoryMetricCache _cache;
    private readonly LinuxMemoryHardwareInfoService _hardware;

    public LinuxMemoryPerformanceService(
        LinuxMemoryInfoReader reader,
        LinuxMemoryMetricCache cache,
        LinuxMemoryHardwareInfoService hardware)
    {
        _reader = reader;
        _cache = cache;
        _hardware = hardware;
    }

    public MemoryPerformanceDto GetMemoryPerformance()
    {
        LinuxMemorySnapshot m = _reader.Read();
        LinuxMemoryHardwareInfo hw = _hardware.GetInfo();

        long usedKb = Math.Max(0, m.TotalKb - m.AvailableKb);
        long totalBytes = m.TotalKb * 1024;

        double reservedGb = hw.InstalledBytes > totalBytes
            ? (hw.InstalledBytes - totalBytes) / BytesPerGb
            : 0;

        return new MemoryPerformanceDto
        {
            TotalMemoryGB = Gb(m.TotalKb),
            UsedMemoryGB = Gb(usedKb),
            AvailableMemoryGB = Gb(m.AvailableKb),
            UsagePercentage = m.TotalKb > 0 ? usedKb / (double)m.TotalKb * 100.0 : 0,
            CommittedGB = Gb(m.CommittedKb),
            CommitLimitGB = Gb(m.CommitLimitKb),
            CachedGB = Gb(m.CachedKb + m.BuffersKb),
            PagedPoolGB = Gb(m.ReclaimableSlabKb),       
            NonPagedPoolGB = Gb(m.UnreclaimableSlabKb),
            HardwareReservedGB = reservedGb,
            SpeedMHz = hw.SpeedMHz,
            ConfiguredSpeedMHz = hw.ConfiguredSpeedMHz,
            SlotsUsed = hw.SlotsUsed,
            TotalSlots = hw.TotalSlots,
            FormFactor = hw.FormFactor,
            CompressedMemoryGB = m.CompressedBytes / BytesPerGb,
            History = _cache.GetSnapshot()
        };
    }

    private static double Gb(long kb) => kb / 1024.0 / 1024.0;
}