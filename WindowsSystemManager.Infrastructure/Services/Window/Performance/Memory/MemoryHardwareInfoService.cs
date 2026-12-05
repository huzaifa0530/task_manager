using System.Management;
using System.Runtime.InteropServices;
namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Memory;

public sealed class MemoryHardwareInfoService
{
    public MemoryHardwareInfo GetHardwareInfo()
    {
        var result = new MemoryHardwareInfo();
        try
        {
            if (GetPhysicallyInstalledSystemMemory(out ulong installedKb))
                result.InstalledMemoryBytes = installedKb * 1024;
        }
        catch
        {
        }
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Capacity, Speed, ConfiguredClockSpeed, FormFactor FROM Win32_PhysicalMemory");
            foreach (ManagementObject item in searcher.Get())
            {
                ulong capacity = Convert.ToUInt64(item["Capacity"] ?? 0UL);
                result.ModuleMemoryBytes += capacity;
                if (item["Speed"] != null)
                    result.SpeedMHz = Math.Max(result.SpeedMHz, Convert.ToInt32(item["Speed"]));
                if (item["ConfiguredClockSpeed"] != null)
                    result.ConfiguredSpeedMHz = Math.Max(result.ConfiguredSpeedMHz, Convert.ToInt32(item["ConfiguredClockSpeed"]));
                if (capacity > 0) result.SlotsUsed++;
                if (result.FormFactor == "Unknown" && item["FormFactor"] != null)
                    result.FormFactor = GetFormFactor(Convert.ToInt32(item["FormFactor"]));
            }
        }
        catch
        {
        }
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT MemoryDevices FROM Win32_PhysicalMemoryArray");
            foreach (ManagementObject item in searcher.Get())
                result.TotalSlots += Convert.ToInt32(item["MemoryDevices"] ?? 0);
        }
        catch
        {
        }
        if (result.InstalledMemoryBytes == 0)
            result.InstalledMemoryBytes = result.ModuleMemoryBytes;
        return result;
    }
    private static string GetFormFactor(int value) => value switch
    {
        8 => "DIMM",
        12 => "SODIMM",
        _ => "Unknown"
    };
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPhysicallyInstalledSystemMemory(out ulong totalMemoryInKilobytes);
}
public sealed class MemoryHardwareInfo
{
    public ulong InstalledMemoryBytes { get; set; }
    public ulong ModuleMemoryBytes { get; set; }
    public int SpeedMHz { get; set; }
    public int ConfiguredSpeedMHz { get; set; }
    public int SlotsUsed { get; set; }
    public int TotalSlots { get; set; }
    public string FormFactor { get; set; } = "Unknown";
}