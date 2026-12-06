using System.Globalization;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Gpu;


public sealed class DrmFdinfoReader
{
    private const long SkipNs = 10_000_000_000;

    private readonly string _procRoot;
    private Dictionary<StateKey, State> _previous = new();
    private long _previousNs = -1;
    private readonly Dictionary<int, long> _skipUntilNs = new();

    public DrmFdinfoReader() : this("/proc") { }
    public DrmFdinfoReader(string procRoot) => _procRoot = procRoot;

    public sealed record ScanResult(
        Dictionary<int, GpuProcessReading> Processes,
        HashSet<int> Readable,     
        HashSet<int> Unsupported,  
        HashSet<int> Pending,     
        bool StatsSeen);

    private readonly record struct StateKey(int Pid, string Device, long Client, string Engine);
    private readonly record struct State(long Ns, long Cycles, long TotalCycles);

    public ScanResult Scan(long nowNs)
    {
        var processes = new Dictionary<int, GpuProcessReading>();
        var readable = new HashSet<int>();
        var unsupported = new HashSet<int>();
        var pending = new HashSet<int>();
        bool statsSeen = false;

        var current = new Dictionary<StateKey, State>();
        double elapsedNs = _previousNs < 0 ? 0 : nowNs - _previousNs;

        foreach (string dir in Directory.EnumerateDirectories(_procRoot))
        {
            if (!int.TryParse(Path.GetFileName(dir), NumberStyles.None, CultureInfo.InvariantCulture, out int pid))
                continue;

            if (_skipUntilNs.TryGetValue(pid, out long until) && nowNs < until)
            {
                readable.Add(pid);
                continue;
            }

            string[] fds;
            try { fds = Directory.GetFileSystemEntries(Path.Combine(dir, "fd")); }
            catch (UnauthorizedAccessException) { _skipUntilNs.Remove(pid); continue; } // not allowed: unknown
            catch (IOException) { continue; }                                          // exited

            readable.Add(pid);

            var seenClients = new HashSet<(string, long)>();
            var engineTotals = new Dictionary<(string Device, string Engine), double>();
            bool hasDrm = false, hasStats = false, measured = false;

            foreach (string fd in fds)
            {
                string? target;
                try { target = new FileInfo(fd).LinkTarget; }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }

                if (target is null || !target.StartsWith("/dev/dri/", StringComparison.Ordinal))
                    continue;

                hasDrm = true;
                string fdName = Path.GetFileName(fd);

                FdInfo info;
                try { info = FdInfo.Parse(File.ReadAllText(Path.Combine(dir, "fdinfo", fdName))); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }

                if (!info.HasStats) continue;
                hasStats = true;
                statsSeen = true;

                string device = info.Pdev ?? info.Driver ?? "";
                long client = info.ClientId >= 0
                    ? info.ClientId
                    : -1000 - (long.TryParse(fdName, out long n) ? n : 0);

                if (!seenClients.Add((device, client))) continue;

                foreach (string engine in info.Engines)
                {
                    var key = new StateKey(pid, device, client, engine);
                    var state = new State(
                        info.EngineNs.GetValueOrDefault(engine, -1),
                        info.Cycles.GetValueOrDefault(engine, -1),
                        info.TotalCycles.GetValueOrDefault(engine, -1));
                    current[key] = state;

                    if (elapsedNs <= 0 || !_previous.TryGetValue(key, out var previous)) continue;

                    double percent = -1;
                    if (state.Cycles >= 0 && state.TotalCycles >= 0 && previous.TotalCycles >= 0)
                    {
                        long totalDelta = state.TotalCycles - previous.TotalCycles;
                        long cycleDelta = state.Cycles - previous.Cycles;
                        if (totalDelta > 0 && cycleDelta >= 0)
                            percent = cycleDelta / (double)totalDelta * 100.0;
                    }
                    else if (state.Ns >= 0 && previous.Ns >= 0)
                    {
                        long nsDelta = state.Ns - previous.Ns;
                        long capacity = Math.Max(1, info.Capacity.GetValueOrDefault(engine, 1));
                        if (nsDelta >= 0)
                            percent = nsDelta / elapsedNs * 100.0 / capacity;
                    }

                    if (percent < 0) continue;

                    measured = true;
                    var engineKey = (device, engine);
                    engineTotals[engineKey] = engineTotals.GetValueOrDefault(engineKey) + percent;
                }
            }

            if (!hasDrm)
            {
                _skipUntilNs[pid] = nowNs + SkipNs;
                continue;
            }

            _skipUntilNs.Remove(pid);

            if (!hasStats) { unsupported.Add(pid); continue; }
            if (!measured) { pending.Add(pid); continue; }

            double best = 0;
            string bestEngine = "N/A";
            foreach (var (key, total) in engineTotals)
            {
                double clamped = Math.Clamp(total, 0, 100);
                if (clamped > best)
                {
                    best = clamped;
                    bestEngine = FriendlyEngineName(key.Engine);
                }
            }

            processes[pid] = new GpuProcessReading(best, bestEngine);
        }

        // Forget exited processes
        foreach (int pid in _skipUntilNs.Keys.Where(p => !readable.Contains(p)).ToList())
            _skipUntilNs.Remove(pid);

        _previous = current;
        _previousNs = nowNs;

        return new ScanResult(processes, readable, unsupported, pending, statsSeen);
    }

    public static string FriendlyEngineName(string engine) => engine switch
    {
        "gfx" or "render" or "rcs" => "3D",
        "compute" or "ccs" => "Compute",
        "dec" => "Video Decode",
        "enc" or "enc_0" or "enc_1" => "Video Encode",
        "video" or "vcs" => "Video",      
        "video-enhance" or "vecs" => "Video Processing",
        "copy" or "dma" or "bcs" => "Copy",
        _ => engine
    };

    public sealed class FdInfo
    {
        public string? Driver { get; private set; }
        public string? Pdev { get; private set; }
        public long ClientId { get; private set; } = -1;
        public Dictionary<string, long> EngineNs { get; } = new();
        public Dictionary<string, long> Cycles { get; } = new();
        public Dictionary<string, long> TotalCycles { get; } = new();
        public Dictionary<string, long> Capacity { get; } = new();

        public bool HasStats => EngineNs.Count > 0 || (Cycles.Count > 0 && TotalCycles.Count > 0);

        public IEnumerable<string> Engines =>
            EngineNs.Keys.Union(Cycles.Keys.Where(TotalCycles.ContainsKey));

        public static FdInfo Parse(string text)
        {
            var info = new FdInfo();

            foreach (string line in text.Split('\n'))
            {
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;

                string key = line[..colon].Trim();
                string value = line[(colon + 1)..].Trim();

                if (key == "drm-driver") info.Driver = value;
                else if (key == "drm-pdev") info.Pdev = value;
                else if (key == "drm-client-id") { if (long.TryParse(value, out long id)) info.ClientId = id; }
                else if (key.StartsWith("drm-engine-capacity-", StringComparison.Ordinal))
                    Store(info.Capacity, key["drm-engine-capacity-".Length..], value);
                else if (key.StartsWith("drm-engine-", StringComparison.Ordinal))
                    Store(info.EngineNs, key["drm-engine-".Length..], value);
                else if (key.StartsWith("drm-total-cycles-", StringComparison.Ordinal))
                    Store(info.TotalCycles, key["drm-total-cycles-".Length..], value);
                else if (key.StartsWith("drm-cycles-", StringComparison.Ordinal))
                    Store(info.Cycles, key["drm-cycles-".Length..], value);
            }

            return info;
        }

        // Values look like "1234 ns" or "1234"
        private static void Store(Dictionary<string, long> target, string name, string value)
        {
            int end = 0;
            while (end < value.Length && char.IsDigit(value[end])) end++;

            if (end > 0 && long.TryParse(value[..end], NumberStyles.None, CultureInfo.InvariantCulture, out long number))
                target[name] = number;
        }
    }
}