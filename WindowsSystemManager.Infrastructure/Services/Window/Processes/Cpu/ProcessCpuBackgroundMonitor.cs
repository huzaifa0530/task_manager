
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace WindowsSystemManager.Infrastructure.Services.Window.Processes.Cpu
{
    public sealed class ProcessCpuBackgroundMonitor : BackgroundService
    {
        private readonly ILogger<ProcessCpuBackgroundMonitor> _logger;
        private readonly ProcessCpuMonitor _cpuMonitor;
        private readonly ProcessCpuUsageCache _cpuUsageCache;

        private readonly ConcurrentDictionary<int, ProcessCpuSnapshot>
            _previousReadings = new();

        public ProcessCpuBackgroundMonitor(
            ILogger<ProcessCpuBackgroundMonitor> logger,
            ProcessCpuMonitor cpuMonitor,
            ProcessCpuUsageCache cpuUsageCache)
        {
            _logger = logger;
            _cpuMonitor = cpuMonitor;
            _cpuUsageCache = cpuUsageCache;
        }

        protected override async Task ExecuteAsync(
            CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(
                TimeSpan.FromSeconds(1));

            try
            {
                while (await timer.WaitForNextTickAsync(stoppingToken))
                {
                    stoppingToken.ThrowIfCancellationRequested();

                    Process[] allProcesses = Process.GetProcesses();
                    HashSet<int> activePids = new();

                    try
                    {
                        foreach (Process process in allProcesses)
                        {
                            stoppingToken.ThrowIfCancellationRequested();

                            try
                            {
                                int processId = process.Id;
                                activePids.Add(processId);

                                if (!TryReadProcess(
                                    processId,
                                    out DateTime creationTime,
                                    out long currentCpuTime))
                                {
                                    continue;
                                }

                                long currentTimestamp =
                                    Stopwatch.GetTimestamp();

                                if (!_previousReadings.TryGetValue(
                                    processId,
                                    out ProcessCpuSnapshot? previousSnapshot) ||
                                    previousSnapshot.CreationTime != creationTime)
                                {
                                    StoreSnapshot(
                                        processId,
                                        creationTime,
                                        currentCpuTime,
                                        currentTimestamp);

                                    _cpuUsageCache.Remove(processId);
                                    continue;
                                }

                                double elapsedSeconds =
                                    (currentTimestamp -
                                     previousSnapshot.LastSampleTime) /
                                    (double)Stopwatch.Frequency;

                                if (elapsedSeconds <= 0)
                                {
                                    continue;
                                }

                                double cpuPercentage =
                                    _cpuMonitor.CalculateCpuUsage(
                                        previousSnapshot.TotalProcessorTime,
                                        currentCpuTime,
                                        elapsedSeconds);

                                if (double.IsFinite(cpuPercentage) &&
                                    cpuPercentage >= 0)
                                {
                                    _cpuUsageCache.Update(
                                        processId,
                                        cpuPercentage);
                                }

                                StoreSnapshot(
                                    processId,
                                    creationTime,
                                    currentCpuTime,
                                    currentTimestamp);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogDebug(
                                    ex,
                                    "Unable to sample CPU for process {ProcessId}.",
                                    GetProcessIdSafely(process));
                            }
                        }
                    }
                    finally
                    {
                        foreach (Process process in allProcesses)
                        {
                            process.Dispose();
                        }
                    }

                    RemoveExitedProcesses(activePids);
                }
            }
            catch (OperationCanceledException) when (
                stoppingToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "CPU background monitoring stopped unexpectedly.");

                throw;
            }
        }

        private bool TryReadProcess(
            int processId,
            out DateTime creationTime,
            out long cpuTime)
        {
            creationTime = default;
            cpuTime = 0;

            try
            {
                using Process process =
                    Process.GetProcessById(processId);

                creationTime = process.StartTime;
            }
            catch (Exception ex) when (
                ex is InvalidOperationException ||
                ex is ArgumentException ||
                ex is System.ComponentModel.Win32Exception ||
                ex is UnauthorizedAccessException)
            {
                return false;
            }

            return _cpuMonitor.TryGetCpuTimes(
                processId,
                out cpuTime);
        }

        private void StoreSnapshot(
            int processId,
            DateTime creationTime,
            long cpuTime,
            long sampleTimestamp)
        {
            _previousReadings[processId] = new ProcessCpuSnapshot
            {
                CreationTime = creationTime,
                TotalProcessorTime = cpuTime,
                LastSampleTime = sampleTimestamp
            };
        }

        private void RemoveExitedProcesses(HashSet<int> activePids)
        {
            foreach (int processId in _previousReadings.Keys)
            {
                if (!activePids.Contains(processId))
                {
                    _previousReadings.TryRemove(
                        processId,
                        out _);

                    _cpuUsageCache.Remove(processId);
                }
            }
        }

        private static int GetProcessIdSafely(Process process)
        {
            try
            {
                return process.Id;
            }
            catch
            {
                return -1;
            }
        }
    }
}
