
using System.Runtime.InteropServices;
using Microsoft.Extensions.Hosting;
namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Memory;

using System.Diagnostics;

public sealed class MemoryMonitor : BackgroundService
{
    private readonly MemoryMetricCache _cache;
    private IntPtr _query;
    private readonly IntPtr[] _counters = new IntPtr[4];
    private bool _pdhReady;
    public MemoryMonitor(MemoryMetricCache cache)
    {
        _cache = cache;
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        InitializeCounters();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                Collect();
            }
        }
        finally
        {
            if (_query != IntPtr.Zero)
            {
                PdhCloseQuery(_query);
                _query = IntPtr.Zero;
            }
        }
    }
    private void InitializeCounters()
    {
        if (PdhOpenQueryW(IntPtr.Zero, UIntPtr.Zero, out _query) != 0)
            return;
        string[] paths =
        {
            @"\Memory\Modified Page List Bytes",
            @"\Memory\Standby Cache Reserve Bytes",
            @"\Memory\Standby Cache Normal Priority Bytes",
            @"\Memory\Standby Cache Core Bytes"
        };
        for (int i = 0; i < paths.Length; i++)
        {
            if (PdhAddEnglishCounterW(_query, paths[i], UIntPtr.Zero, out _counters[i]) != 0)
            {
                PdhCloseQuery(_query);
                _query = IntPtr.Zero;
                return;
            }
        }
        _pdhReady = PdhCollectQueryData(_query) == 0;
    }
    private void Collect()
    {
        var status = new MemoryStatusEx
        {
            Length = (uint)Marshal.SizeOf<MemoryStatusEx>()
        };
        if (!GlobalMemoryStatusEx(ref status))
            return;
        ulong total = status.TotalPhys;
        ulong available = status.AvailPhys;
        ulong used = total > available ? total - available : 0;
        var info = new PerformanceInformation
        {
            Size = (uint)Marshal.SizeOf<PerformanceInformation>()
        };
        ulong cached = 0;
        if (_pdhReady && PdhCollectQueryData(_query) == 0)
        {
            foreach (var counter in _counters)
            {
                if (PdhGetFormattedCounterValue(counter, 0x00000400, out _, out var value) == 0 &&
                    (value.CStatus == 0 || value.CStatus == 1) &&
                    value.LongValue > 0)
                {
                    cached += (ulong)value.LongValue;
                }
            }
        }
        ulong committed = 0;
        ulong commitLimit = 0;
        ulong pagedPool = 0;
        ulong nonPagedPool = 0;
        if (GetPerformanceInfo(out info, info.Size))
        {
            committed = info.CommitTotal.ToUInt64() * info.PageSize.ToUInt64();
            commitLimit = info.CommitLimit.ToUInt64() * info.PageSize.ToUInt64();
            pagedPool = info.KernelPaged.ToUInt64() * info.PageSize.ToUInt64();
            nonPagedPool = info.KernelNonpaged.ToUInt64() * info.PageSize.ToUInt64();
        }
        _cache.Update(new MemoryMetric
        {
            TotalMemoryBytes = total,
            UsedMemoryBytes = used,
            AvailableMemoryBytes = available,
            UsagePercentage = total > 0 ? (double)used / total * 100 : 0,
            CommittedMemoryBytes = committed,
            CommitLimitBytes = commitLimit,
            CachedMemoryBytes = cached,
            PagedPoolBytes = pagedPool,
            NonPagedPoolBytes = nonPagedPool,
            CompressedMemoryBytes = GetCompressedMemoryBytes()
        });
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPerformanceInfo(out PerformanceInformation info, uint size);
    [DllImport("pdh.dll", EntryPoint = "PdhOpenQueryW", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQueryW(IntPtr dataSource, UIntPtr userData, out IntPtr query);
    [DllImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounterW(IntPtr query, string path, UIntPtr userData, out IntPtr counter);
    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out PdhFormattedCounterValue value);
    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }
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
    [StructLayout(LayoutKind.Sequential)]
    private struct PdhFormattedCounterValue
    {
        public uint CStatus;
        public long LongValue;
    }
    private static ulong GetCompressedMemoryBytes()
    {
        ulong total = 0;
        foreach (var process in Process.GetProcessesByName("Memory Compression"))
        {
            using (process)
            {
                try
                {
                    total += (ulong)Math.Max(0, process.WorkingSet64);
                }
                catch
                {
                }
            }
        }
        return total;
    }
}
