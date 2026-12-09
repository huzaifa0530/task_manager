
using Microsoft.Extensions.Logging;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using WindowsSystemManager.Application.DTOs.Processes;
using WindowsSystemManager.Application.Interfaces.Processes;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Cpu;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Disk;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Gpu;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Memory;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Network;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Power;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.User;

namespace WindowsSystemManager.Infrastructure.Services.Window.Processes
{
    public class ProcessService : IProcessService
    {
        private readonly ILogger<ProcessService> _logger;
        private readonly PowerUsageMonitor _powerMonitor;
        private readonly ProcessNetworkMonitor _networkMonitor;
        private readonly ProcessCpuUsageCache _cpuUsageCache;
        private readonly ProcessMemoryMonitor _memoryMonitor;
        private readonly ProcessDiskUsageCache _diskUsageCache;
        private readonly GpuUsageCache _gpuUsageCache;
        private readonly ProcessUserMonitor _processUserMonitor;

        public ProcessService(
            ILogger<ProcessService> logger,
            PowerUsageMonitor powerMonitor,
            ProcessNetworkMonitor networkMonitor,
            ProcessCpuUsageCache cpuUsageCache,
            ProcessMemoryMonitor memoryMonitor,
            ProcessDiskUsageCache diskUsageCache,
            GpuUsageCache gpuUsageCache,
            ProcessUserMonitor processUserMonitor)
        {
            _logger = logger;
            _powerMonitor = powerMonitor;
            _networkMonitor = networkMonitor;
            _cpuUsageCache = cpuUsageCache;
            _memoryMonitor = memoryMonitor;
            _diskUsageCache = diskUsageCache;
            _gpuUsageCache = gpuUsageCache;
            _processUserMonitor = processUserMonitor;
        }

        public async Task<List<ProcessDto>> GetAllProcesses()
        {
            Process[] allProcesses = Array.Empty<Process>();

            try
            {
                List<ProcessDto> processes = new();
                allProcesses = Process.GetProcesses();

                var activeProcessIds = allProcesses
                    .Select(p => p.Id)
                    .ToHashSet();

                foreach (Process p in allProcesses)
                {
                    int processId = p.Id;

                    if (processId == 0)
                    {
                        p.Dispose();
                        continue;
                    }

                    try
                    {
                        using (p)
                        {
                            double cpuUsage = -1;

                            if (_cpuUsageCache.TryGetCpuUsage(
                                    processId,
                                    out double cachedCpu))
                            {
                                cpuUsage = cachedCpu;
                            }

                            ulong privateWorkingSet =
                                _memoryMonitor.GetPrivateWorkingSet(processId);

                            var diskRate = _diskUsageCache.GetRates(processId);

                            double readMBps = diskRate.ReadMBps;
                            double writeMBps = diskRate.WriteMBps;

                            var networkRate =
                                _networkMonitor.GetProcessNetworkRate(processId);

                            double downloadBytesPerSecond =
                                networkRate?.DownloadBytesPerSecond ?? 0;

                            double uploadBytesPerSecond =
                                networkRate?.UploadBytesPerSecond ?? 0;

                            double totalNetworkBytesPerSecond =
                                downloadBytesPerSecond + uploadBytesPerSecond;

                            double networkMbps =
                                (totalNetworkBytesPerSecond * 8) / 1_000_000;

                            var gpuMetric = _gpuUsageCache.Get(processId);

                            double gpuUsage =
                                gpuMetric?.UsagePercentage ?? 0;

                            var powerMetric = _powerMonitor.Calculate(
                                processId,
                                cpuUsage,
                                gpuUsage,
                                readMBps,
                                writeMBps);

                            var sessionStatuses =
                                _processUserMonitor.GetSessionStatuses();

                            uint? sessionId =
                                _processUserMonitor.GetProcessSessionId(processId);

                            string sessionStatus =
                                sessionId.HasValue &&
                                sessionStatuses.TryGetValue(
                                    sessionId.Value,
                                    out var status)
                                    ? status
                                    : "Unknown";

                            DateTime startTime = p.StartTime;

                            processes.Add(new ProcessDto
                            {
                                ProcessId = p.Id,
                                ProcessName = p.ProcessName,
                                ExecutablePath = GetExecutablePath(p),
                                MemoryUsage = (long)privateWorkingSet,
                                StartTime = startTime,
                                Status = "Running",
                                CPU = cpuUsage,
                                Memory = (privateWorkingSet / (1024.0 * 1024.0))
                                    .ToString("F2") + " MB",
                                Disk = $"Read: {readMBps:F2} MB/s | Write: {writeMBps:F2} MB/s",
                                Network = $"{networkMbps:F1} Mbps ,Download: {downloadBytesPerSecond:F2} B/s | Upload: {uploadBytesPerSecond:F2} B/s",
                                GPU = gpuUsage.ToString("F2") + "%",
                                GPU_engine = gpuMetric?.Engine ?? "N/A",
                                Power_usage = powerMetric.PowerUsage,
                                Power_usage_trend = powerMetric.PowerTrend,
                                username = _processUserMonitor.GetProcessUserName(
                                    processId,
                                    startTime),
                                DiskReadMBps = readMBps,
                                DiskWriteMBps = writeMBps,
                                NetworkUploadBytesPerSecond = uploadBytesPerSecond,
                                NetworkDownloadBytesPerSecond = downloadBytesPerSecond,
                                GPUUsagePercentage = gpuUsage,
                                SessionId = sessionId,
                                SessionStatus = sessionStatus
                            });
                        }
                    }
                    catch (Win32Exception ex) when (ex.NativeErrorCode == 5)
                    {
                        _logger.LogWarning(
                            ex,
                            "Access denied for process {ProcessId}.",
                            processId);
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Access denied while retrieving process {ProcessId}.",
                            processId);
                    }
                    catch (InvalidOperationException ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Process {ProcessId} is no longer available.",
                            processId);
                    }
                    catch (ArgumentException ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Invalid process argument for process {ProcessId}.",
                            processId);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(
                            ex,
                            "Unexpected error while retrieving process {ProcessId}.",
                            processId);
                    }
                }

                _powerMonitor.RemoveExitedProcesses(activeProcessIds);

                _logger.LogInformation(
                    "Retrieved {Count} processes.",
                    processes.Count);

                return processes;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to retrieve Windows processes.");

                throw;
            }
            finally
            {
                foreach (Process process in allProcesses)
                {
                    process.Dispose();
                }
            }
        }

        public ProcessDto GetProcessById(int Pid)
        {
            try
            {
                using (Process process = Process.GetProcessById(Pid))
                {
                    ProcessDto processDto = new()
                    {
                        ProcessId = process.Id,
                        ProcessName = process.ProcessName,
                        ExecutablePath = GetExecutablePath(process),
                        MemoryUsage = process.WorkingSet64,
                        StartTime = process.StartTime
                    };

                    return processDto;
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogError(ex, "Access denied while reading process.");
                throw;
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogError(ex, "Process is no longer available.");
                throw;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 5)
            {
                _logger.LogWarning(ex, "Access denied while reading process.");
                throw;
            }
            catch (ArgumentException ex)
            {
                _logger.LogError(ex, "Invalid process ID.");
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to retrieve process.");
                throw;
            }
        }

        private static string GetExecutablePath(Process process)
        {
            try
            {
                return process.MainModule?.FileName ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
