
using System.Runtime.InteropServices;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Cpu;

//this file is used to gete overe cpu udage using native tSystemTimes fuction and then collectiing data to calcuate usage
public class SystemCpuMonitor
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

    //converting 32 bith to 64bit by Shift its bits 32 positions to the left
    private static ulong ToUInt64(FILETIME fileTime)
    {
        return ((ulong)fileTime.HighDateTime << 32)
               | fileTime.LowDateTime;
    }

    private ulong _previousIdle;
    private ulong _previousKernel;
    private ulong _previousUser;
    private bool _hasPreviousSample;

    public double GetCpuUsage()
    {
        if (!GetSystemTimes(
                out FILETIME idle,
                out FILETIME kernel,
                out FILETIME user))
        {
            throw new InvalidOperationException(
                "Unable to retrieve system CPU times.");
        }

        ulong currentIdle = ToUInt64(idle);
        ulong currentKernel = ToUInt64(kernel);
        ulong currentUser = ToUInt64(user);

        if (!_hasPreviousSample)
        {
            _previousIdle = currentIdle;
            _previousKernel = currentKernel;
            _previousUser = currentUser;
            _hasPreviousSample = true;

            return 0;
        }

        ulong idleDelta = currentIdle - _previousIdle;
        ulong kernelDelta = currentKernel - _previousKernel;
        ulong userDelta = currentUser - _previousUser;

        ulong totalDelta = kernelDelta + userDelta;

        _previousIdle = currentIdle;
        _previousKernel = currentKernel;
        _previousUser = currentUser;

        if (totalDelta == 0)
            return 0;

        double cpuUsage =
            (1.0 - ((double)idleDelta / totalDelta)) * 100.0;

        return Math.Clamp(cpuUsage, 0, 100);
    }
}
