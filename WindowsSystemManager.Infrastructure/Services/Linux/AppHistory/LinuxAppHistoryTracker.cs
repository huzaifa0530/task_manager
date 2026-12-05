using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace WindowsSystemManager.Infrastructure.Services.Linux.AppHistory;

public sealed class LinuxAppHistoryTracker : BackgroundService
{
    private const int ScClockTicks = 2;        
    private const uint KernelThreadFlag = 0x00200000;

    [DllImport("libc", EntryPoint = "sysconf", SetLastError = true)]
    private static extern long Sysconf(int name);

    private static readonly TimeSpan SampleInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(30);

    private readonly ILogger<LinuxAppHistoryTracker> _logger;
    private readonly string _file;
    private readonly long _clockTicks;
    private readonly object _lock = new();
    private readonly Dictionary<string, double> _totals; 

    private Dictionary<(int, long), long>? _previous;  

    public LinuxAppHistoryTracker(ILogger<LinuxAppHistoryTracker> logger)
    {
        _logger = logger;

        long ticks = Sysconf(ScClockTicks);
        _clockTicks = ticks > 0 ? ticks : 100;

        _file = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify),
            "WindowsSystemManager", "app-history.json");

        _totals = Load();
    }

    public Dictionary<string, double> GetTotals()
    {
        lock (_lock) return new Dictionary<string, double>(_totals);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        using var timer = new PeriodicTimer(SampleInterval);
        DateTime lastSave = DateTime.UtcNow;

        try
        {
            do
            {
                try
                {
                    Sample();

                    if (DateTime.UtcNow - lastSave >= SaveInterval)
                    {
                        Save();
                        lastSave = DateTime.UtcNow;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Linux app history refresh failed.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }
        finally
        {
            try { Save(); }
            catch (Exception ex) { _logger.LogError(ex, "Could not save app history."); }
        }
    }

    private void Sample()
    {
        var current = new Dictionary<(int, long), long>();

        foreach (string directory in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(directory), out int pid))
                continue;

            try
            {
                string stat = File.ReadAllText(Path.Combine(directory, "stat"));
                int open = stat.IndexOf('(');
                int close = stat.LastIndexOf(')');
                if (open < 0 || close <= open) continue;

                string[] f = stat[(close + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 20) continue;

                // Kernel threads are not apps
                if ((uint.Parse(f[6], CultureInfo.InvariantCulture) & KernelThreadFlag) != 0)
                    continue;

                long cpu = long.Parse(f[11], CultureInfo.InvariantCulture)
                         + long.Parse(f[12], CultureInfo.InvariantCulture);
                var key = (pid, long.Parse(f[19], CultureInfo.InvariantCulture));
                current[key] = cpu;

                if (_previous is null) continue;

                long delta = cpu - _previous.GetValueOrDefault(key);
                if (delta <= 0) continue;

                string name = stat[(open + 1)..close];
                lock (_lock)
                {
                    _totals[name] = _totals.GetValueOrDefault(name) + delta / (double)_clockTicks;
                }
            }
            catch (IOException) { /* process exited */ }
            catch (UnauthorizedAccessException) { }
        }

        _previous = current;
    }

    private Dictionary<string, double> Load()
    {
        try
        {
            if (File.Exists(_file))
            {
                return JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(_file))
                       ?? new();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not read {File}, starting empty.", _file);
        }

        return new();
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);

        string temp = _file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(GetTotals()));
        File.Move(temp, _file, overwrite: true);
    }
}