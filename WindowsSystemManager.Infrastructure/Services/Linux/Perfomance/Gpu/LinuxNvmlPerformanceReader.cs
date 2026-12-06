using System.Runtime.InteropServices;
using System.Text;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Gpu;

public sealed class LinuxNvmlPerformanceReader : IDisposable
{
    private const int Success = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct NvmlMemory
    {
        public ulong Total;
        public ulong Free;
        public ulong Used;
    }

    private static class Native
    {
        private const string Lib = "libnvidia-ml.so.1";

        [DllImport(Lib)] public static extern int nvmlInit_v2();
        [DllImport(Lib)] public static extern int nvmlShutdown();
        [DllImport(Lib)] public static extern int nvmlDeviceGetCount_v2(out uint count);
        [DllImport(Lib)] public static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport(Lib)] public static extern int nvmlSystemGetDriverVersion([Out] byte[] version, uint length);
        [DllImport(Lib)] public static extern int nvmlDeviceGetMemoryInfo(IntPtr device, out NvmlMemory memory);
        [DllImport(Lib)] public static extern int nvmlDeviceGetEncoderUtilization(IntPtr device, out uint utilization, out uint samplingPeriodUs);
        [DllImport(Lib)] public static extern int nvmlDeviceGetDecoderUtilization(IntPtr device, out uint utilization, out uint samplingPeriodUs);
    }

    private readonly List<IntPtr> _handles = new();
    private readonly bool _initialized;

    public bool IsAvailable => _handles.Count > 0;

    public LinuxNvmlPerformanceReader()
    {
        try
        {
            if (Native.nvmlInit_v2() != Success) return;
            _initialized = true;

            if (Native.nvmlDeviceGetCount_v2(out uint count) != Success) return;

            for (uint i = 0; i < count; i++)
            {
                if (Native.nvmlDeviceGetHandleByIndex_v2(i, out IntPtr handle) == Success)
                    _handles.Add(handle);
            }
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        catch (BadImageFormatException) { }
    }

    public string? GetDriverVersion()
    {
        if (!_initialized) return null;

        try
        {
            var buffer = new byte[96];

            return Native.nvmlSystemGetDriverVersion(buffer, (uint)buffer.Length) == Success
                ? Encoding.ASCII.GetString(buffer).TrimEnd('\0')
                : null;
        }
        catch (EntryPointNotFoundException) { return null; }
    }

    public (long Total, long Used)? GetMemory(int index)
    {
        if (index < 0 || index >= _handles.Count) return null;

        try
        {
            return Native.nvmlDeviceGetMemoryInfo(_handles[index], out NvmlMemory m) == Success
                ? ((long)m.Total, (long)m.Used)
                : null;
        }
        catch (EntryPointNotFoundException) { return null; }
    }

    public (double Encoder, double Decoder)? GetVideoUtilization(int index)
    {
        if (index < 0 || index >= _handles.Count) return null;

        try
        {
            IntPtr handle = _handles[index];

            double encoder = Native.nvmlDeviceGetEncoderUtilization(handle, out uint enc, out _) == Success ? enc : 0;
            double decoder = Native.nvmlDeviceGetDecoderUtilization(handle, out uint dec, out _) == Success ? dec : 0;

            return (encoder, decoder);
        }
        catch (EntryPointNotFoundException) { return null; }
    }

    public void Dispose()
    {
        if (!_initialized) return;

        try { Native.nvmlShutdown(); }
        catch (DllNotFoundException) { }
    }
}