using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Hosting;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Disk;

public sealed class DiskMonitor : BackgroundService
{
    private readonly DiskMetricCache _cache;
    private readonly DiskHardwareInfoService _hardware;
    private IntPtr _query;
    private readonly Dictionary<int, DiskCounters> _counters = new();

    public DiskMonitor(DiskMetricCache cache, DiskHardwareInfoService hardware)
    {
        _cache = cache;
        _hardware = hardware;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        int status = PdhOpenQueryW(null, IntPtr.Zero, out _query);
        if (status != 0)
            throw new InvalidOperationException($"PDH query initialization failed: 0x{status:X8}");

        try
        {
            InitializeCounters();

            // If no counters first time, wait and try again - DON'T crash
            int retry = 0;
            while (_counters.Count == 0 && retry < 5 && !stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(2000, stoppingToken);
                InitializeCounters();
                retry++;
            }

            if (_counters.Count == 0)
            {
                // Still 0 after 5 tries - just keep service alive, don't throw
                // It will retry in loop below
                await Task.Delay(5000, stoppingToken);
            }

            PdhCollectQueryData(_query);
            await Task.Delay(1100, stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                int collectStatus = PdhCollectQueryData(_query);
                if (collectStatus == 0)
                {
                    // If counters became empty, try to re-init
                    if (_counters.Count == 0)
                    {
                        InitializeCounters();
                    }

                    foreach (var item in _counters)
                    {
                        var counters = item.Value;
                        var metric = new DiskMetric
                        {
                            ActiveTimePercent = ReadCounter(counters.ActiveTime),
                            AverageResponseTimeMs = ReadCounter(counters.ResponseTime) * 1000d,
                            ReadSpeedKBps = ReadCounter(counters.ReadBytes) / 1024d,
                            WriteSpeedKBps = ReadCounter(counters.WriteBytes) / 1024d
                        };
                        metric.ActiveTimePercent = Math.Clamp(metric.ActiveTimePercent, 0, 100);
                        _cache.Update(item.Key, metric);
                    }
                }
                await Task.Delay(1000, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            foreach (var counters in _counters.Values)
                counters.Dispose();
            _counters.Clear();
            if (_query != IntPtr.Zero)
            {
                PdhCloseQuery(_query);
                _query = IntPtr.Zero;
            }
        }
    }

    private void InitializeCounters()
    {
        // Clear old failed counters before retry
        foreach (var old in _counters.Values)
            old.Dispose();
        _counters.Clear();

        foreach (var disk in _hardware.GetDisks())
        {
            string instance = GetInstanceName(disk.DiskNumber);
            if (string.IsNullOrWhiteSpace(instance))
                instance = "_Total";

            var counters = new DiskCounters();
            bool success =
                AddCounter(instance, "% Disk Time", out counters.ActiveTime) &&
                AddCounter(instance, "Avg. Disk sec/Transfer", out counters.ResponseTime) &&
                AddCounter(instance, "Disk Read Bytes/sec", out counters.ReadBytes) &&
                AddCounter(instance, "Disk Write Bytes/sec", out counters.WriteBytes);

            if (success)
                _counters[disk.DiskNumber] = counters;
            else
                counters.Dispose();
        }
    }

    private static string GetInstanceName(int diskNumber)
    {
        try
        {
            // Real names from Windows: "0 C: D:", "_Total"
            var names = new PerformanceCounterCategory("PhysicalDisk")
                .GetInstanceNames();

            // 1. Try exact disk: "0 C: D:"
            var match = names.FirstOrDefault(n =>
                n.StartsWith(diskNumber.ToString() + " ", StringComparison.Ordinal));

            if (!string.IsNullOrWhiteSpace(match))
                return match;

            // 2. If disk has no letter, try just "0"
            var match2 = names.FirstOrDefault(n =>
                n.Equals(diskNumber.ToString(), StringComparison.Ordinal));
            if (!string.IsNullOrWhiteSpace(match2))
                return match2;

            // 3. Fallback - this is what typeperf used and it worked
            if (names.Contains("_Total"))
                return "_Total";

            return "_Total";
        }
        catch
        {
            return "_Total";
        }
    }

    private bool AddCounter(string instance, string counterName, out IntPtr counter)
    {
        string path = $"\\PhysicalDisk({instance})\\{counterName}";
        int result = PdhAddEnglishCounterW(_query, path, IntPtr.Zero, out counter);
        return result == 0;
    }

    private static double ReadCounter(IntPtr counter)
    {
        if (counter == IntPtr.Zero)
            return 0;
        int result = PdhGetFormattedCounterValue(counter, 0x00000200, out _, out var value);
        if (result != 0 || value.CStatus != 0)
            return 0;
        return double.IsFinite(value.DoubleValue) ? value.DoubleValue : 0;
    }

    private sealed class DiskCounters : IDisposable
    {
        public IntPtr ActiveTime;
        public IntPtr ResponseTime;
        public IntPtr ReadBytes;
        public IntPtr WriteBytes;

        public void Dispose()
        {
            if (ActiveTime != IntPtr.Zero) PdhRemoveCounter(ActiveTime);
            if (ResponseTime != IntPtr.Zero) PdhRemoveCounter(ResponseTime);
            if (ReadBytes != IntPtr.Zero) PdhRemoveCounter(ReadBytes);
            if (WriteBytes != IntPtr.Zero) PdhRemoveCounter(WriteBytes);
            ActiveTime = IntPtr.Zero;
            ResponseTime = IntPtr.Zero;
            ReadBytes = IntPtr.Zero;
            WriteBytes = IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    private struct PdhValue
    {
        [FieldOffset(0)] public uint CStatus;
        [FieldOffset(8)] public double DoubleValue;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern int PdhOpenQueryW(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern int PdhAddEnglishCounterW(IntPtr query, string fullCounterPath, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern int PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern int PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out PdhValue value);

    [DllImport("pdh.dll")]
    private static extern int PdhRemoveCounter(IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern int PdhCloseQuery(IntPtr query);
}