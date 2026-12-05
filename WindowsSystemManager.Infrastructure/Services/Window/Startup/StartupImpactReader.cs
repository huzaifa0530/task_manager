// Project: WindowsSystemManager.Infrastructure
// Path:    Services/Startup/StartupImpactReader.cs  (new file)
// Reads the boot measurements Windows saves in:
//   C:\Windows\System32\WDI\LogFiles\StartupInfo\<SID>_StartupInfo<N>.xml
// and turns them into Task Manager's High / Medium / Low startup impact.
// Needs Administrator rights to read that folder. NOT compiled or tested here.
using System.Security.Principal;
using System.Xml.Linq;

namespace WindowsSystemManager.Infrastructure.Services.Window.Startup;

public static class StartupImpactReader
{
    private const string Folder = @"C:\Windows\System32\WDI\LogFiles\StartupInfo";

    // true  = a startup program's impact includes the processes it started (Chrome's crash handler, etc.)
    // false = only the program's own process.
    // This is my best guess of what Task Manager does. If your numbers differ, try false.
    private static readonly bool IncludeChildProcesses = true;

    public sealed record Usage(double CpuMs, long DiskBytes);

    private sealed record Proc(
        string Name, int Pid, string Start, int ParentPid, string ParentStart, long CpuUs, long DiskBytes);

    /// <summary>Usage per program path (full .exe path), newest boot first.</summary>
    public static Dictionary<string, Usage> Load()
    {
        var result = new Dictionary<string, Usage>(StringComparer.OrdinalIgnoreCase);

        try
        {
            if (!Directory.Exists(Folder)) return result;

            string sid = WindowsIdentity.GetCurrent().User?.Value ?? "";

            var files = Directory.GetFiles(Folder, "*.xml")
                .Where(f => sid.Length == 0 ||
                            Path.GetFileName(f).StartsWith(sid, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => File.GetLastWriteTimeUtc(f));

            foreach (var file in files)
            {
                try
                {
                    // A program found in a newer boot keeps that (newer) measurement.
                    foreach (var (exe, usage) in ReadFile(file))
                        result.TryAdd(exe, usage);
                }
                catch
                {
                    // Unreadable or malformed file: skip it.
                }
            }
        }
        catch
        {
            // Folder not readable (not Administrator?): return what we have.
        }

        return result;
    }

    // Task Manager's rules:
    //   High   : CPU > 1 s            or disk > 3 MB
    //   Medium : CPU 300 ms - 1 s     or disk 300 KB - 3 MB
    //   Low    : below both
    public static string Classify(Usage u)
    {
        if (u.CpuMs > 1000 || u.DiskBytes > 3L * 1024 * 1024) return "High";
        if (u.CpuMs >= 300 || u.DiskBytes >= 300L * 1024) return "Medium";
        return "Low";
    }

    private static Dictionary<string, Usage> ReadFile(string path)
    {
        XDocument doc;
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            doc = XDocument.Load(fs);

        var procs = (doc.Root?.Elements("Process") ?? Enumerable.Empty<XElement>())
            .Select(p => new Proc(
                Name: (string?)p.Attribute("Name") ?? "",
                Pid: (int?)p.Attribute("PID") ?? 0,
                Start: ((string?)p.Element("StartTime") ?? "").Trim(),
                ParentPid: (int?)p.Element("ParentPID") ?? 0,
                ParentStart: ((string?)p.Element("ParentStartTime") ?? "").Trim(),
                CpuUs: (long?)p.Element("CpuUsage") ?? 0,
                DiskBytes: (long?)p.Element("DiskUsage") ?? 0))
            .Where(p => p.Name.Length > 0)
            .ToList();

        // A process is identified by PID + start time (PIDs can be reused).
        var byKey = new Dictionary<(int, string), Proc>();
        foreach (var p in procs) byKey.TryAdd((p.Pid, p.Start), p);

        var children = procs.ToLookup(p => (p.ParentPid, p.ParentStart));

        var totals = new Dictionary<string, Usage>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in procs)
        {
            // Skip helper copies started by the same program (e.g. chrome.exe started by chrome.exe);
            // they are counted under their parent below.
            if (byKey.TryGetValue((root.ParentPid, root.ParentStart), out var parent) &&
                string.Equals(parent.Name, root.Name, StringComparison.OrdinalIgnoreCase))
                continue;

            long cpuUs = root.CpuUs;
            long disk = root.DiskBytes;

            if (IncludeChildProcesses)
            {
                var seen = new HashSet<(int, string)> { (root.Pid, root.Start) };
                var queue = new Queue<Proc>(children[(root.Pid, root.Start)]);

                while (queue.Count > 0)
                {
                    var child = queue.Dequeue();
                    if (!seen.Add((child.Pid, child.Start))) continue;

                    cpuUs += child.CpuUs;
                    disk += child.DiskBytes;

                    foreach (var grandChild in children[(child.Pid, child.Start)])
                        queue.Enqueue(grandChild);
                }
            }

            double cpuMs = cpuUs / 1000.0;
            totals[root.Name] = totals.TryGetValue(root.Name, out var existing)
                ? new Usage(existing.CpuMs + cpuMs, existing.DiskBytes + disk)
                : new Usage(cpuMs, disk);
        }

        return totals;
    }
}