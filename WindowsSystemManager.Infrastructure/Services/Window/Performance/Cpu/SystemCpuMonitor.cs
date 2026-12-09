
using System.Runtime.InteropServices;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Cpu;

public sealed class SystemCpuMonitor
{
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(
        out FILETIME idleTime,
        out FILETIME kernelTime,
        out FILETIME userTime);

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint LowDateTime;
        public uint HighDateTime;
    }

    private readonly object _lock = new();

    private ulong _previousIdle;
    private ulong _previousKernel;
    private ulong _previousUser;
    private bool _hasPreviousSample;

    private static ulong ToUInt64(FILETIME fileTime)
    {
        return ((ulong)fileTime.HighDateTime << 32)
               | fileTime.LowDateTime;
    }

    public double GetCpuUsage()
    {
        if (!GetSystemTimes(
            out FILETIME idle,
            out FILETIME kernel,
            out FILETIME user))
        {
            throw new InvalidOperationException(
                $"Unable to retrieve system CPU times. Windows error: {Marshal.GetLastWin32Error()}");
        }

        ulong currentIdle = ToUInt64(idle);
        ulong currentKernel = ToUInt64(kernel);
        ulong currentUser = ToUInt64(user);

        lock (_lock)
        {
            if (!_hasPreviousSample)
            {
                StoreSnapshot(currentIdle, currentKernel, currentUser);
                return -1;
            }

            if (currentIdle < _previousIdle ||
                currentKernel < _previousKernel ||
                currentUser < _previousUser)
            {
                StoreSnapshot(currentIdle, currentKernel, currentUser);
                return -1;
            }

            ulong idleDelta = currentIdle - _previousIdle;
            ulong kernelDelta = currentKernel - _previousKernel;
            ulong userDelta = currentUser - _previousUser;

            StoreSnapshot(currentIdle, currentKernel, currentUser);

            if (kernelDelta < idleDelta)
                return -1;

            ulong totalDelta = kernelDelta + userDelta;

            if (totalDelta == 0)
                return -1;

            double cpuUsage =
                (1.0 - ((double)idleDelta / totalDelta)) * 100.0;

            if (!double.IsFinite(cpuUsage))
                return -1;

            return Math.Clamp(cpuUsage, 0, 100);
        }
    }

    private void StoreSnapshot(
        ulong idle,
        ulong kernel,
        ulong user)
    {
        _previousIdle = idle;
        _previousKernel = kernel;
        _previousUser = user;
        _hasPreviousSample = true;
    }
}
