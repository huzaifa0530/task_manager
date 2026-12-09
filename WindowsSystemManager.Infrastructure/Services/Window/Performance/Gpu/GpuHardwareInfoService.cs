
using System.Management;
using System.Runtime.InteropServices;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Gpu;

public sealed class GpuHardwareInfoService
{
    private const uint CmDrpLocationInformation = 0x0000000E;

    public GpuHardwareInfo GetGpuHardwareInfo()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, DriverVersion, DriverDate, PNPDeviceID, AdapterRAM FROM Win32_VideoController");

            using var collection = searcher.Get();

            foreach (ManagementObject gpu in collection)
            {
                using (gpu)
                {
                    string pnpId = gpu["PNPDeviceID"]?.ToString() ?? string.Empty;

                    long? dedicatedMemory = null;

                    if (long.TryParse(gpu["AdapterRAM"]?.ToString(), out long ram) && ram > 0)
                        dedicatedMemory = ram;

                    return new GpuHardwareInfo
                    {
                        Name = gpu["Name"]?.ToString() ?? "Unknown",
                        DriverVersion = gpu["DriverVersion"]?.ToString() ?? "Unknown",
                        DriverDate = ConvertDriverDate(gpu["DriverDate"]?.ToString()),
                        DirectXVersion = GetDirectXVersion(),
                        FeatureLevel = "Unavailable",
                        PhysicalLocation = GetPhysicalLocation(pnpId),
                        DedicatedMemoryTotal = dedicatedMemory,
                        SharedMemoryTotal = null
                    };
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[GPU] WMI failed: {ex.Message}");
        }

        return new GpuHardwareInfo
        {
            Name = "Unknown",
            DriverVersion = "Unknown",
            DriverDate = "Unknown",
            DirectXVersion = "Unavailable",
            FeatureLevel = "Unavailable",
            PhysicalLocation = "Unavailable",
            DedicatedMemoryTotal = null,
            SharedMemoryTotal = null
        };
    }

    private static string GetPhysicalLocation(string pnpId)
    {
        if (string.IsNullOrWhiteSpace(pnpId))
            return "Unavailable";

        IntPtr buffer = IntPtr.Zero;

        try
        {
            if (CM_Locate_DevNodeW(out uint devNode, pnpId, 0) != 0)
                return "Unavailable";

            buffer = Marshal.AllocHGlobal(1024);

            uint size = 1024;

            uint result = CM_Get_DevNode_Registry_PropertyW(
                devNode,
                CmDrpLocationInformation,
                out uint dataType,
                buffer,
                ref size,
                0);

            if (result != 0 || dataType != 1)
                return "Unavailable";

            return Marshal.PtrToStringUni(buffer)?.TrimEnd('\0') ?? "Unavailable";
        }
        catch
        {
            return "Unavailable";
        }
        finally
        {
            if (buffer != IntPtr.Zero)
                Marshal.FreeHGlobal(buffer);
        }
    }

    private static string ConvertDriverDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "Unknown";

        try
        {
            return ManagementDateTimeConverter
                .ToDateTime(value)
                .ToString("yyyy-MM-dd");
        }
        catch
        {
            return "Unknown";
        }
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint CM_Locate_DevNodeW(
        out uint deviceNode,
        string deviceId,
        uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint CM_Get_DevNode_Registry_PropertyW(
        uint deviceNode,
        uint property,
        out uint registryDataType,
        IntPtr buffer,
        ref uint bufferLength,
        uint flags);


private static string GetDirectXVersion()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\DirectX");

            string? version = key?.GetValue("Version")?.ToString();

            if (string.IsNullOrWhiteSpace(version))
                return "Unknown";

            if (Version.TryParse(version, out var parsed))
            {
                if (parsed.Major >= 4 && parsed.Minor >= 9)
                    return "12";
            }

            return "Unknown";
        }
        catch
        {
            return "Unknown";
        }
    }
}
public sealed class GpuHardwareInfo
{
    public string Name { get; set; } = "Unknown";
    public string DriverVersion { get; set; } = "Unknown";
    public string DriverDate { get; set; } = "Unknown";
    public string DirectXVersion { get; set; } = "Unavailable";
    public string FeatureLevel { get; set; } = "Unavailable";
    public string PhysicalLocation { get; set; } = "Unavailable";
    public long? DedicatedMemoryTotal { get; set; }
    public long? SharedMemoryTotal { get; set; }
}
