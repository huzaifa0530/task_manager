
using System.Management;
using System.Runtime.InteropServices;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Cpu;

public sealed class CpuHardwareInfoService
{
    private const int RelationCache = 2;
    private const int ErrorInsufficientBuffer = 122;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetLogicalProcessorInformationEx(
        int relationshipType,
        IntPtr buffer,
        ref uint returnedLength);

    public CpuHardwareInfo GetCpuHardwareInfo()
    {
        using var searcher = new ManagementObjectSearcher(
            @"SELECT Name, MaxClockSpeed, CurrentClockSpeed,
                     NumberOfCores, NumberOfLogicalProcessors,
                     VirtualizationFirmwareEnabled
              FROM Win32_Processor");

        using var results = searcher.Get();

        var processors = results.Cast<ManagementObject>().ToList();

        if (processors.Count == 0)
        {
            throw new InvalidOperationException(
                "Unable to retrieve CPU hardware information.");
        }

try
  {
         var firstProcessor = processors[0];
            double baseSpeedMHz =Convert.ToDouble(firstProcessor["MaxClockSpeed"] ?? 0);

       double currentSpeedMHz =Convert.ToDouble(firstProcessor["CurrentClockSpeed"] ?? 0);

            var cacheInfo = GetCacheInformation();

          return new CpuHardwareInfo
            {
                ProcessorName =
                    firstProcessor["Name"]?.ToString()?.Trim() ?? "Unknown",

             BaseSpeedGHz = Math.Round(baseSpeedMHz / 1000.0, 2),

                CurrentSpeedGHz = Math.Round(currentSpeedMHz / 1000.0, 2),

                Sockets = processors.Count,

                Cores = processors.Sum(p =>Convert.ToInt32(p["NumberOfCores"] ?? 0)),

                LogicalProcessors = processors.Sum(p =>
                    Convert.ToInt32(p["NumberOfLogicalProcessors"] ?? 0)),

                VirtualizationEnabled = processors.Any(p => p["VirtualizationFirmwareEnabled"] is bool enabled
                    && enabled),

                L1CacheKB = cacheInfo.L1CacheKB,
                L2CacheKB = cacheInfo.L2CacheKB,
                L3CacheKB = cacheInfo.L3CacheKB
            };
        }
        finally
        {
            foreach (var processor in processors)
            {
                processor.Dispose();
            }
        }
    }

    private static CpuCacheInformation GetCacheInformation()
    {
        uint bufferSize = 0;

        bool firstCall = GetLogicalProcessorInformationEx(
            RelationCache,
            IntPtr.Zero,
            ref bufferSize);

        int error = Marshal.GetLastWin32Error();

        if (firstCall || error != ErrorInsufficientBuffer)
        {
            throw new InvalidOperationException(
                $"Unable to get CPU cache buffer size. Windows error: {error}");
        }

        IntPtr buffer = Marshal.AllocHGlobal((int)bufferSize);
        try
        {
            if (!GetLogicalProcessorInformationEx(
                    RelationCache,
                    buffer,
                    ref bufferSize))
            {
                throw new InvalidOperationException(
                    $"Unable to retrieve CPU cache information. Windows error: {Marshal.GetLastWin32Error()}");
            }
            long l1CacheBytes = 0;
            long l2CacheBytes = 0;
            long l3CacheBytes = 0;
            int offset = 0;
            int totalLength = (int)bufferSize;
            while (offset < totalLength)
            {
                int relationship = Marshal.ReadInt32(buffer, offset);
                int structureSize = Marshal.ReadInt32(buffer, offset + 4);
                if (structureSize <= 0 ||
                    offset + structureSize > totalLength)
                {
                    break;
                }
                if (relationship == RelationCache)
                {
                    byte cacheLevel = Marshal.ReadByte(buffer, offset + 8);

                    long cacheSizeBytes =
                        (uint)Marshal.ReadInt32(buffer, offset + 12);

                    switch (cacheLevel)
                    {
                        case 1:
                            l1CacheBytes += cacheSizeBytes;
                            break;
                        case 2:
                            l2CacheBytes += cacheSizeBytes;
                            break;
                        case 3:
                            l3CacheBytes += cacheSizeBytes;
                            break;
                    }
                }
                offset += structureSize;
            }

            return new CpuCacheInformation
            {
                L1CacheKB = l1CacheBytes / 1024,
                L2CacheKB = l2CacheBytes / 1024,
                L3CacheKB = l3CacheBytes / 1024
            };
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}
public sealed class CpuHardwareInfo
{
    public string ProcessorName { get; set; } = "Unknown";

    public double BaseSpeedGHz { get; set; }

    public double CurrentSpeedGHz { get; set; }

    public int Sockets { get; set; }

    public int Cores { get; set; }

    public int LogicalProcessors { get; set; }

    public bool VirtualizationEnabled { get; set; }

    public long L1CacheKB { get; set; }

    public long L2CacheKB { get; set; }

    public long L3CacheKB { get; set; }
}

public sealed class CpuCacheInformation
{
    public long L1CacheKB { get; set; }

    public long L2CacheKB { get; set; }

    public long L3CacheKB { get; set; }
}
