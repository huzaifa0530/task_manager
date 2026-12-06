using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WindowsSystemManager.Application.DTOs.Peromomance;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Network;

public sealed record LinuxThroughputSnapshot(
    double SendKbps,
    double ReceiveKbps,
    List<WifiThroughputSampleDto> History);

public sealed class LinuxNetworkMonitor : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);
    private const int HistoryCapacity = 60;

    private readonly LinuxNetworkInterfaceSelector _selector;
    private readonly ILogger<LinuxNetworkMonitor> _logger;

    private readonly object _lock = new();
    private readonly Queue<WifiThroughputSampleDto> _history = new();
    private double _sendKbps;
    private double _receiveKbps;

    private string? _previousInterface;
    private long _previousTx;
    private long _previousRx;
    private DateTime _previousTime;

    public LinuxNetworkMonitor(
        LinuxNetworkInterfaceSelector selector,
        ILogger<LinuxNetworkMonitor> logger)
    {
        _selector = selector;
        _logger = logger;
    }

    public LinuxThroughputSnapshot GetCurrent()
    {
        lock (_lock)
            return new LinuxThroughputSnapshot(_sendKbps, _receiveKbps, _history.ToList());
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        using var timer = new PeriodicTimer(Interval);

        try
        {
            do { Sample(); }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Sample()
    {
        try
        {
            string? name = _selector.Select().ActiveInterface;
            DateTime now = DateTime.UtcNow;
            double sendKbps = 0;
            double receiveKbps = 0;

            long? tx = name is null ? null : LinuxSysfs.ReadLong($"/sys/class/net/{name}/statistics/tx_bytes");
            long? rx = name is null ? null : LinuxSysfs.ReadLong($"/sys/class/net/{name}/statistics/rx_bytes");

            if (name is not null && tx.HasValue && rx.HasValue)
            {
                if (_previousInterface == name)
                {
                    double elapsed = (now - _previousTime).TotalSeconds;

                    if (elapsed > 0 && tx.Value >= _previousTx && rx.Value >= _previousRx)
                    {
                        sendKbps = (tx.Value - _previousTx) * 8d / elapsed / 1000d;
                        receiveKbps = (rx.Value - _previousRx) * 8d / elapsed / 1000d;
                    }
                }

                _previousInterface = name;
                _previousTx = tx.Value;
                _previousRx = rx.Value;
                _previousTime = now;
            }
            else
            {
                _previousInterface = null;
            }

            lock (_lock)
            {
                _sendKbps = Math.Round(sendKbps, 2);
                _receiveKbps = Math.Round(receiveKbps, 2);

                _history.Enqueue(new WifiThroughputSampleDto
                {
                    Timestamp = now,
                    SendKbps = _sendKbps,
                    ReceiveKbps = _receiveKbps
                });

                while (_history.Count > HistoryCapacity)
                    _history.Dequeue();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to sample Linux network throughput.");
        }
    }
}