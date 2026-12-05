
using System.Runtime.InteropServices;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Cpu;

public sealed class CpuSystemStatisticsService
{
    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool GetPerformanceInfo(
        out PerformanceInformation performanceInformation,
        uint size);

    [DllImport("kernel32.dll")]
    private static extern ulong GetTickCount64();

    [StructLayout(LayoutKind.Sequential)]
    private struct PerformanceInformation
    {
        public uint Size;

        public UIntPtr CommitTotal;
        public UIntPtr CommitLimit;
        public UIntPtr CommitPeak;

        public UIntPtr PhysicalTotal;
        public UIntPtr PhysicalAvailable;

        public UIntPtr SystemCache;

        public UIntPtr KernelTotal;
        public UIntPtr KernelPaged;
        public UIntPtr KernelNonpaged;

        public UIntPtr PageSize;

        public uint HandleCount;
        public uint ProcessCount;
        public uint ThreadCount;
    }
    public CpuSystemStatistics GetSystemStatistics()
    {
        var information = new PerformanceInformation
        {
            Size = (uint)Marshal.SizeOf<PerformanceInformation>()
        };

        bool success = GetPerformanceInfo(
            out information,
            information.Size);

        if (!success)
        {
            throw new InvalidOperationException(
                $"GetPerformanceInfo failed. Windows error: {Marshal.GetLastWin32Error()}");
        }

        ulong uptimeMilliseconds = GetTickCount64();

        TimeSpan uptime =
            TimeSpan.FromMilliseconds(uptimeMilliseconds);

        return new CpuSystemStatistics
        {
            Processes = information.ProcessCount,

            Threads = information.ThreadCount,

            Handles = information.HandleCount,

            UptimeSeconds = uptimeMilliseconds / 1000,

            Uptime =
                $"{(long)uptime.TotalDays}:" +
                $"{uptime.Hours:00}:" +
                $"{uptime.Minutes:00}:" +
                $"{uptime.Seconds:00}"
        };
    }
}

public sealed class CpuSystemStatistics
{
    public uint Processes { get; set; }

    public uint Threads { get; set; }

    public uint Handles { get; set; }

    public ulong UptimeSeconds { get; set; }

    public string Uptime { get; set; } = "0:00:00:00";
}
