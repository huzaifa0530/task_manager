
using System.Diagnostics;
using System.Globalization;

namespace WindowsSystemManager.Infrastructure.Services.Window.Processes.Gpu;
public sealed class GpuMetric
{
    public double UsagePercentage { get; set; }
    public string Engine { get; set; } = "N/A";
}
public static class GpuMonitor
{
    public static async Task<Dictionary<int, GpuMetric>> GetGpuMetricsAsync()
    {
        var results = new Dictionary<int, GpuMetric>();

        var counters = new List<(
            int ProcessId,
            string Engine,
            PerformanceCounter Counter)>();

        try
        {
            var category = new PerformanceCounterCategory("GPU Engine");

            foreach (string instance in category.GetInstanceNames())
            {
                string[] parts = instance.Split('_');

                int pidIndex = Array.IndexOf(parts, "pid");
                int engineIndex = Array.IndexOf(parts, "engtype");

                if (pidIndex < 0 || pidIndex + 1 >= parts.Length)
                    continue;

                if (!int.TryParse(
                    parts[pidIndex + 1],
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int processId))
                    continue;

                string engine = engineIndex >= 0 && engineIndex + 1 < parts.Length
                    ? parts[engineIndex + 1]
                    : "Unknown";

                try
                {
                    var counter = new PerformanceCounter(
                        "GPU Engine",
                        "Utilization Percentage",
                        instance,
                        true);

                    counters.Add((processId, engine, counter));

                    counter.NextValue();
                }
                catch (InvalidOperationException)
                {
                }
                catch (ArgumentException)
                {
                }
            }

            await Task.Delay(100);

            foreach (var item in counters)
            {
                try
                {
                    double usage = item.Counter.NextValue();

                    if (double.IsNaN(usage) || double.IsInfinity(usage) || usage < 0)
                        continue;

             // GpuMonitor.cs - replace the MAX logic with SUM
if (!results.TryGetValue(item.ProcessId, out var existing))
{
    results[item.ProcessId] = new GpuMetric
    {
        UsagePercentage = Math.Clamp(usage, 0, 100),
        Engine = item.Engine
    };
}
else
{
    existing.UsagePercentage = Math.Clamp(existing.UsagePercentage + usage, 0, 100);
    // keep the engine with highest usage for display
    if (usage > 0) existing.Engine = item.Engine;
}
                }
                catch (Exception e)
                {
                }
            
            }

            return results;
        }
        finally
        {
            foreach (var item in counters)
                item.Counter.Dispose();
        }
    }
}
