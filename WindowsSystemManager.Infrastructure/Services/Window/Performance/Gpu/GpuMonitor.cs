using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Gpu;

public sealed class GpuMonitor : BackgroundService
{
    private static readonly Regex EnginePattern = new(@"pid_(?<pid>\d+)_luid_(?<luid>0x[0-9a-fA-F]+_0x[0-9a-fA-F]+)_phys_(?<phys>\d+)_eng_(?<eng>\d+)_engtype_(?<type>.+)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex MemoryPattern = new(@"luid_(?<luid>0x[0-9a-fA-F]+_0x[0-9a-fA-F]+)_phys_(?<phys>\d+)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private readonly GpuHistoryCache _cache;
    private readonly ILogger<GpuMonitor> _logger;
    private readonly Dictionary<string, PerformanceCounter> _counters = new();
    private readonly object _lock = new();
    public GpuMonitor(GpuHistoryCache cache, ILogger<GpuMonitor> logger)
    {
        _cache = cache;
        _logger = logger;
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                Collect();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GPU collection failed");
            }
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
    private void Collect()
    {
        lock (_lock)
        {
            var metric = new GpuMetric();
            var engineValues = new Dictionary<string, double>();
            var memoryValues = new Dictionary<string, long>();
            var instances = new Dictionary<string, string[]>();
            foreach (var category in new[] { "GPU Engine", "GPU Adapter Memory" })
            {
                if (!PerformanceCounterCategory.Exists(category))
                    continue;
                instances[category] = new PerformanceCounterCategory(category).GetInstanceNames();
            }
            AddCounters("GPU Engine", "Utilization Percentage", instances);
            AddCounters("GPU Adapter Memory", "Dedicated Usage", instances);
            AddCounters("GPU Adapter Memory", "Shared Usage", instances);
            foreach (var item in _counters)
            {
                try
                {
                    double value = item.Value.NextValue();
                    string[] parts = item.Key.Split('|', 3);
                    if (parts.Length != 3)
                        continue;
                    string category = parts[0];
                    string counterName = parts[1];
                    string instance = parts[2];
                    if (category == "GPU Engine")
                    {
                        var match = EnginePattern.Match(instance);
                        if (!match.Success)
                            continue;
                        string type = match.Groups["type"].Value;
                        string engineKey = $"{match.Groups["luid"].Value}|{match.Groups["phys"].Value}|{match.Groups["eng"].Value}|{type}";
                        engineValues[engineKey] = engineValues.GetValueOrDefault(engineKey) + Math.Max(0, value);
                    }
                    else if (category == "GPU Adapter Memory")
                    {
                        var match = MemoryPattern.Match(instance);
                        if (!match.Success)
                            continue;
                        string key = $"{match.Groups["luid"].Value}|{match.Groups["phys"].Value}|{counterName}";
                        memoryValues[key] = Math.Max(0, (long)value);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Could not read GPU counter {Counter}", item.Key);
                }
            }
            var engineGroups = engineValues
                .Select(x => new
                {
                    Key = x.Key,
                    Type = x.Key[(x.Key.LastIndexOf('|') + 1)..],
                    Usage = Math.Clamp(x.Value, 0, 100)
                })
                .GroupBy(x => x.Type, StringComparer.OrdinalIgnoreCase);
            foreach (var group in engineGroups)
            {
                double busiest = group.Max(x => x.Usage);
                switch (group.Key.ToLowerInvariant())
                {
                    case "3d":
                        metric.Usage3D = busiest;
                        break;
                    case "copy":
                        metric.UsageCopy = busiest;
                        break;
                    case "videodecode":
                        metric.UsageVideoDecode = busiest;
                        break;
                    case "videoprocessing":
                        metric.UsageVideoProcessing = busiest;
                        break;
                }
            }
            metric.DedicatedMemoryUsed = memoryValues
                .Where(x => x.Key.EndsWith("|Dedicated Usage", StringComparison.OrdinalIgnoreCase))
                .Sum(x => x.Value);
            metric.SharedMemoryUsed = memoryValues
                .Where(x => x.Key.EndsWith("|Shared Usage", StringComparison.OrdinalIgnoreCase))
                .Sum(x => x.Value);
            _cache.Update(metric);
        }
    }
    private void AddCounters(string category, string counterName, Dictionary<string, string[]> instances)
    {
        if (!instances.TryGetValue(category, out var names))
            return;
        foreach (string instance in names)
        {
            string key = $"{category}|{counterName}|{instance}";
            if (_counters.ContainsKey(key))
                continue;
            try
            {
                var counter = new PerformanceCounter(category, counterName, instance, true);
                counter.NextValue();
                _counters[key] = counter;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Could not initialize GPU counter {Counter}", key);
            }
        }
        var valid = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string key in _counters.Keys
                     .Where(x => x.StartsWith($"{category}|{counterName}|", StringComparison.OrdinalIgnoreCase)
                         && !valid.Contains(x[(x.LastIndexOf('|') + 1)..]))
                     .ToList())
        {
            _counters[key].Dispose();
            _counters.Remove(key);
        }
    }
    public override void Dispose()
    {
        lock (_lock)
        {
            foreach (var counter in _counters.Values)
                counter.Dispose();
            _counters.Clear();
        }
        base.Dispose();
    }
}