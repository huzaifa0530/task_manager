
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Parsers.Kernel;
using Microsoft.Diagnostics.Tracing.Session;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace WindowsSystemManager.Infrastructure.Services.Window.Processes.Disk;

public sealed class ProcessDiskEtwMonitor
{
    private const string SessionName = "WindowsSystemManager-Disk";
    private readonly ProcessDiskUsageCache _cache;
    private readonly ConcurrentDictionary<ulong, PendingDiskIo> _pendingRequests = new();
    private long _eventCount;

    public ProcessDiskEtwMonitor(ProcessDiskUsageCache cache)
    {
        _cache = cache;
    }

    public void Run(CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
            return;

        using var session = new TraceEventSession(SessionName)
        {
            StopOnDispose = true
        };

        try
        {
            session.EnableKernelProvider(
                KernelTraceEventParser.Keywords.DiskIO |
                KernelTraceEventParser.Keywords.DiskIOInit);

            var parser = session.Source.Kernel;

            parser.DiskIOReadInit += data =>
                RegisterRequest(data.Irp, data.ProcessID, DiskIoType.Read);

            parser.DiskIOWriteInit += data =>
                RegisterRequest(data.Irp, data.ProcessID, DiskIoType.Write);

     parser.DiskIORead += data =>
    CompleteRequest(data.Irp, data.TransferSize, DiskIoType.Read, data.ProcessID);

parser.DiskIOWrite += data =>
    CompleteRequest(data.Irp, data.TransferSize, DiskIoType.Write, data.ProcessID);
            parser.ProcessEndGroup += data =>
                _cache.RemoveProcess(data.ProcessID);

            using var registration = cancellationToken.Register(
                () => session.Stop(true));

            session.Source.Process();
        }
        finally
        {
            _pendingRequests.Clear();
        }
    }

    private void RegisterRequest(ulong irp, int processId, DiskIoType type)
    {
        if (irp == 0 || processId <= 0)
            return;

        _pendingRequests[irp] = new PendingDiskIo(
            processId, type, Stopwatch.GetTimestamp());

        if ((Interlocked.Increment(ref _eventCount) & 1023) == 0)
            RemoveExpiredRequests();
    }
private void CompleteRequest(ulong irp, int transferSize, DiskIoType expectedType, int fallbackProcessId = 0)
{
    if (irp == 0 || transferSize <= 0)
        return;

    int processId = fallbackProcessId;

    if (_pendingRequests.TryRemove(irp, out var request))
    {
        if (request.Type != expectedType)
            return;
        processId = request.ProcessId;
    }

    if (processId <= 0)
        return;

    if (expectedType == DiskIoType.Read)
        _cache.AddReadBytes(processId, transferSize);
    else
        _cache.AddWriteBytes(processId, transferSize);
}

    private void RemoveExpiredRequests()
    {
        long now = Stopwatch.GetTimestamp();

        foreach (var item in _pendingRequests)
        {
            if (Stopwatch.GetElapsedTime(item.Value.Timestamp, now) >
                TimeSpan.FromSeconds(5))
            {
                _pendingRequests.TryRemove(item.Key, out _);
            }
        }
    }

    private enum DiskIoType
    {
        Read,
        Write
    }

    private sealed record PendingDiskIo(
        int ProcessId,
        DiskIoType Type,
        long Timestamp);
}
