namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Gpu;

public sealed class LinuxGpuMemoryReader
{
    private readonly LinuxNvmlPerformanceReader _nvml;

    public LinuxGpuMemoryReader(LinuxNvmlPerformanceReader nvml) => _nvml = nvml;

    public (long Dedicated, long Shared) ReadUsed(LinuxGpuHardwareInfo hardware)
    {
        if (hardware.NvmlIndex is int index)
        {
            var memory = _nvml.GetMemory(index);
            return (memory?.Used ?? 0, 0);
        }

        if (hardware.DevicePath is null)
            return (0, 0);

        long dedicated = LinuxSysfs.ReadLong(Path.Combine(hardware.DevicePath, "mem_info_vram_used")) ?? 0;
        long shared = LinuxSysfs.ReadLong(Path.Combine(hardware.DevicePath, "mem_info_gtt_used")) ?? 0;

        return (dedicated, shared);
    }
}