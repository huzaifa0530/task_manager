using System.Runtime.InteropServices;
using System.Text;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Gpu;


public sealed class NvmlClient : IDisposable
{
    private const int Success = 0, InsufficientSize = 7;

    [StructLayout(LayoutKind.Sequential)]
    private struct UtilizationSample
    {
        public uint Pid;
        public ulong TimeStamp;
        public uint Sm, Mem, Enc, Dec;
    }

    private static class Native
    {
        private const string Lib = "libnvidia-ml.so.1";

        [DllImport(Lib)] public static extern int nvmlInit_v2();
        [DllImport(Lib)] public static extern int nvmlShutdown();
        [DllImport(Lib)] public static extern int nvmlDeviceGetCount_v2(out uint count);
        [DllImport(Lib)] public static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport(Lib)] public static extern int nvmlDeviceGetName(IntPtr device, [Out] byte[] name, uint length);
        [DllImport(Lib)] public static extern int nvmlDeviceGetPowerUsage(IntPtr device, out uint milliWatts);
        [DllImport(Lib)] public static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr device, out uint milliWatts);
        [DllImport(Lib)] public static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out uint gpu, out uint memory);
        [DllImport(Lib)]
        public static extern int nvmlDeviceGetProcessUtilization(
            IntPtr device, [Out] UtilizationSample[]? samples, ref uint count, ulong lastSeenTimeStamp);
    }

    private readonly List<IntPtr> _handles = new();
    private ulong[] _lastSeen = Array.Empty<ulong>();

    public bool IsAvailable { get; }

    public NvmlClient()
    {
        try
        {
            if (Native.nvmlInit_v2() != Success) return;

            if (Native.nvmlDeviceGetCount_v2(out uint count) == Success)
            {
                for (uint i = 0; i < count; i++)
                {
                    if (Native.nvmlDeviceGetHandleByIndex_v2(i, out IntPtr handle) == Success)
                        _handles.Add(handle);
                }
            }

            _lastSeen = new ulong[_handles.Count];
            IsAvailable = _handles.Count > 0;
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        catch (BadImageFormatException) { }
    }

    public (List<GpuDeviceReading> Devices, Dictionary<int, GpuProcessReading> Processes)? Read()
    {
        if (!IsAvailable) return null;

        var devices = new List<GpuDeviceReading>();
        var processes = new Dictionary<int, GpuProcessReading>();

        for (int i = 0; i < _handles.Count; i++)
        {
            IntPtr handle = _handles[i];

            var nameBytes = new byte[96];
            string name = Native.nvmlDeviceGetName(handle, nameBytes, (uint)nameBytes.Length) == Success
                ? Encoding.ASCII.GetString(nameBytes).TrimEnd('\0')
                : "NVIDIA GPU";

            double? busy = Native.nvmlDeviceGetUtilizationRates(handle, out uint gpu, out _) == Success ? gpu : null;
            double? watts = Native.nvmlDeviceGetPowerUsage(handle, out uint mw) == Success ? mw / 1000.0 : null;
            double? limit = Native.nvmlDeviceGetEnforcedPowerLimit(handle, out uint limitMw) == Success && limitMw > 0
                ? limitMw / 1000.0 : null;

            devices.Add(new GpuDeviceReading($"nvidia{i}", "NVIDIA", name, busy, watts, limit));

            foreach (var sample in ReadProcessSamples(i, handle))
            {
                (double Value, string Engine) best = (sample.Sm, "3D / Compute");
                if (sample.Enc > best.Value) best = (sample.Enc, "Video Encode");
                if (sample.Dec > best.Value) best = (sample.Dec, "Video Decode");

                int pid = (int)sample.Pid;
                double value = Math.Clamp(best.Value, 0, 100);

                if (!processes.TryGetValue(pid, out var existing) || value > existing.UsagePercent)
                    processes[pid] = new GpuProcessReading(value, value > 0 ? best.Engine : "N/A");
            }
        }

        return (devices, processes);
    }

    private IEnumerable<UtilizationSample> ReadProcessSamples(int index, IntPtr handle)
    {
        uint count = 0;
        int result = Native.nvmlDeviceGetProcessUtilization(handle, null, ref count, _lastSeen[index]);
        if ((result != InsufficientSize && result != Success) || count == 0) return Array.Empty<UtilizationSample>();

        var buffer = new UtilizationSample[count + 8];
        uint size = (uint)buffer.Length;
        if (Native.nvmlDeviceGetProcessUtilization(handle, buffer, ref size, _lastSeen[index]) != Success)
            return Array.Empty<UtilizationSample>();

        var samples = buffer.Take((int)size).ToList();
        if (samples.Count > 0) _lastSeen[index] = samples.Max(s => s.TimeStamp);

        return samples.GroupBy(s => s.Pid).Select(g => g.OrderBy(s => s.TimeStamp).Last());
    }

    public void Dispose()
    {
        if (!IsAvailable) return;
        try { Native.nvmlShutdown(); } catch (DllNotFoundException) { }
    }
}