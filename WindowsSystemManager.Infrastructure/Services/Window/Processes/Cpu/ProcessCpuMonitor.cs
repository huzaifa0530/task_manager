
using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;
using System;
using System.Runtime.InteropServices;

namespace WindowsSystemManager.Infrastructure.Services.Window.Processes.Cpu
{
    public class ProcessCpuMonitor
    {
        private readonly ILogger<ProcessCpuMonitor> _logger;

        public ProcessCpuMonitor(ILogger<ProcessCpuMonitor> logger)
        {
            _logger = logger;
        }

        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [StructLayout(LayoutKind.Sequential)]
        public struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeProcessHandle OpenProcess(
            uint dwDesiredAccess,
            bool bInheritHandle,
            uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(
            SafeProcessHandle hProcess,
            out FILETIME lpCreationTime,
            out FILETIME lpExitTime,
            out FILETIME lpKernelTime,
            out FILETIME lpUserTime);

        public bool TryGetCpuTimes(int processId, out long totalCpuTime)
        {
            totalCpuTime = 0;

            if (processId <= 0)
                return false;

            using SafeProcessHandle handle = OpenProcess(
                PROCESS_QUERY_LIMITED_INFORMATION,
                false,
                (uint)processId);

            if (handle == null || handle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();

                _logger.LogDebug(
                    "Unable to open process {ProcessId}. Error: {Error}",
                    processId,
                    error);

                return false;
            }

            if (!GetProcessTimes(
                handle,
                out _,
                out _,
                out FILETIME kernelTime,
                out FILETIME userTime))
            {
                int error = Marshal.GetLastWin32Error();

                _logger.LogDebug(
                    "Unable to retrieve CPU times for process {ProcessId}. Error: {Error}",
                    processId,
                    error);

                return false;
            }

            long kernel = ConvertFileTimeToLong(kernelTime);
            long user = ConvertFileTimeToLong(userTime);

            totalCpuTime = kernel + user;

            return true;
        }

        public double CalculateCpuUsage(
            long previousCpuTime,
            long currentCpuTime,
            double elapsedSeconds)
        {
            if (currentCpuTime < previousCpuTime ||
                elapsedSeconds <= 0)
            {
                return -1;
            }

            double cpuSeconds =
                (currentCpuTime - previousCpuTime) / 10_000_000.0;

            double cpuPercentage =
                (cpuSeconds /
                (elapsedSeconds * Environment.ProcessorCount)) * 100;

            return Math.Clamp(cpuPercentage, 0, 100);
        }

        private static long ConvertFileTimeToLong(FILETIME time)
        {
            return ((long)time.dwHighDateTime << 32) |
                   time.dwLowDateTime;
        }
    }
}
