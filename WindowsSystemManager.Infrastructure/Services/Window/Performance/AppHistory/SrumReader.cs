// Project: WindowsSystemManager.Infrastructure
// Path:    Services/Performance/AppHistory/SrumReader.cs
// NuGet:   Microsoft.Database.ManagedEsent --version 2.0.4
// Requires: Windows + the API process running as Administrator.
// Only packaged (Store) apps are returned, like Task Manager's "App history" tab.
// NOT compiled or tested here.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Isam.Esent.Interop;
using Microsoft.Win32;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.AppHistory;

public sealed record SrumAppRecord(
    string Name,
    double CpuSeconds,
    long NetworkBytes,
    long MeteredBytes,
    long TileBytes);

public sealed class SrumReader
{
    private const string SrumPath = @"C:\Windows\System32\sru\SRUDB.dat";

    private const string AppResourceTable = "{D10CA2FE-6FCF-4F6D-848E-B2E99266FA89}";
    private const string NetworkUsageTable = "{973F5D5C-1D90-4944-BE8E-24B94231A174}";
    // Windows push notifications (tile / toast / badge / raw). UNVERIFIED guess for "Tile updates".
    private const string PushTable = "{D10CA2FE-6FCF-4F6D-848E-B2E99266FA86}";
    private const string IdMapTable = "SruDbIdMapTable";

    private const string PackagesKey =
        @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHLoadIndirectString(string pszSource, StringBuilder pszOutBuf, int cchOutBuf, IntPtr ppvReserved);

    public IReadOnlyList<SrumAppRecord> Read(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "srum_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var copy = Path.Combine(tempDir, "SRUDB.dat");

        try
        {
            CopyLockedDatabase(copy);
            EnsureCleanShutdown(copy);

            var cycles = new Dictionary<int, long>();
            var net = new Dictionary<int, long>();

            using var instance = new Instance("srum_" + Guid.NewGuid().ToString("N"));
            instance.Parameters.Recovery = false;
            instance.Parameters.CircularLog = true;
            instance.Parameters.NoInformationEvent = true;
            instance.Init();

            using var session = new Session(instance);
            Api.JetAttachDatabase(session, copy, AttachDatabaseGrbit.ReadOnly);
            Api.JetOpenDatabase(session, copy, null, out JET_DBID dbid, OpenDatabaseGrbit.ReadOnly);

            var names = ReadIdMap(session, dbid);

            using (var t = new Table(session, dbid, AppResourceTable, OpenTableGrbit.ReadOnly))
            {
                var cols = Api.GetColumnDictionary(session, t);
                if (Api.TryMoveFirst(session, t))
                {
                    do
                    {
                        ct.ThrowIfCancellationRequested();
                        var ts = Api.RetrieveColumnAsDateTime(session, t, cols["TimeStamp"]);
                        if (ts is null || ts < fromUtc || ts > toUtc) continue;

                        int app = Api.RetrieveColumnAsInt32(session, t, cols["AppId"]) ?? -1;
                        long fg = Api.RetrieveColumnAsInt64(session, t, cols["ForegroundCycleTime"]) ?? 0;
                        long bg = Api.RetrieveColumnAsInt64(session, t, cols["BackgroundCycleTime"]) ?? 0;
                        cycles[app] = cycles.GetValueOrDefault(app) + fg + bg;
                    } while (Api.TryMoveNext(session, t));
                }
            }

            using (var t = new Table(session, dbid, NetworkUsageTable, OpenTableGrbit.ReadOnly))
            {
                var cols = Api.GetColumnDictionary(session, t);
                if (Api.TryMoveFirst(session, t))
                {
                    do
                    {
                        ct.ThrowIfCancellationRequested();
                        var ts = Api.RetrieveColumnAsDateTime(session, t, cols["TimeStamp"]);
                        if (ts is null || ts < fromUtc || ts > toUtc) continue;

                        int app = Api.RetrieveColumnAsInt32(session, t, cols["AppId"]) ?? -1;
                        long sent = Api.RetrieveColumnAsInt64(session, t, cols["BytesSent"]) ?? 0;
                        long recv = Api.RetrieveColumnAsInt64(session, t, cols["BytesRecvd"]) ?? 0;
                        net[app] = net.GetValueOrDefault(app) + sent + recv;
                    } while (Api.TryMoveNext(session, t));
                }
            }

            // Tile updates: sum of tile-type push payloads. Wrapped in try/catch because the
            // table or its columns may differ; if so, tile updates simply stay 0.
            var tiles = new Dictionary<int, long>();
            try
            {
                using var t = new Table(session, dbid, PushTable, OpenTableGrbit.ReadOnly);
                var cols = Api.GetColumnDictionary(session, t);
                if (Api.TryMoveFirst(session, t))
                {
                    do
                    {
                        ct.ThrowIfCancellationRequested();
                        var ts = Api.RetrieveColumnAsDateTime(session, t, cols["TimeStamp"]);
                        if (ts is null || ts < fromUtc || ts > toUtc) continue;

                        if (ReadInt(session, t, cols["NotificationType"]) != 1) continue; // 1 = tile

                        int app = Api.RetrieveColumnAsInt32(session, t, cols["AppId"]) ?? -1;
                        tiles[app] = tiles.GetValueOrDefault(app) + ReadInt(session, t, cols["PayloadSize"]);
                    } while (Api.TryMoveNext(session, t));
                }
            }
            catch (EsentErrorException) { /* table missing: ignore */ }
            catch (KeyNotFoundException) { /* column missing: ignore */ }

            double cyclesPerSecond = GetCyclesPerSecond();

            // Add up usage per package family (all versions of one package merge into one row).
            var usage = new Dictionary<string, (long Cycles, long Net, long Tile)>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in cycles.Keys.Union(net.Keys).Union(tiles.Keys))
            {
                if (!names.TryGetValue(id, out var raw)) continue;
                var family = ToFamilyKey(raw);
                if (family is null) continue;

                var cur = usage.GetValueOrDefault(family);
                usage[family] = (cur.Cycles + cycles.GetValueOrDefault(id),
                                 cur.Net + net.GetValueOrDefault(id),
                                 cur.Tile + tiles.GetValueOrDefault(id));
            }

            // One row per visible Store app, with 0 for apps that have no usage (like Task Manager).
            return StoreAppCatalog.Load()
                .Select(app =>
                {
                    usage.TryGetValue(app.FamilyName, out var u);
                    return new SrumAppRecord(
                        Name: app.DisplayName,
                        CpuSeconds: u.Cycles / cyclesPerSecond,
                        NetworkBytes: u.Net,
                        MeteredBytes: 0, // TODO: unverified data source
                        TileBytes: u.Tile);
                })
                .ToList();
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { /* best effort */ }
        }
    }

    private static void CopyLockedDatabase(string destination)
    {
        var (exit, stdout, stderr) = RunEsentutl($"/y \"{SrumPath}\" /vss /d \"{destination}\" /o", 120_000);

        if (exit != 0 || !File.Exists(destination))
            throw new InvalidOperationException(
                $"Copying SRUDB.dat failed. Run the API as Administrator. {stdout} {stderr}");
    }

    // The live database is copied while Windows is writing to it, so the copy is usually
    // in "Dirty Shutdown" state. ESE refuses to open it until it is repaired.
    // Repair only touches OUR temporary copy, never the real SRUDB.dat.
    private static void EnsureCleanShutdown(string dbCopy)
    {
        var (_, header, _) = RunEsentutl($"/mh \"{dbCopy}\" /o", 60_000);
        if (header.Contains("Clean Shutdown", StringComparison.OrdinalIgnoreCase)) return;

        var (exit, stdout, stderr) = RunEsentutl($"/p \"{dbCopy}\" /o", 180_000);
        if (exit != 0)
            throw new InvalidOperationException($"Repairing the SRUM copy failed. {stdout} {stderr}");
    }

    private static (int ExitCode, string StdOut, string StdErr) RunEsentutl(string args, int timeoutMs)
    {
        var psi = new ProcessStartInfo("esentutl.exe", args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,   // so a confirmation prompt cannot block forever
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Cannot start esentutl.exe.");
        try { p.StandardInput.WriteLine("Y"); p.StandardInput.Close(); } catch { /* ignore */ }

        var outTask = p.StandardOutput.ReadToEndAsync();
        var errTask = p.StandardError.ReadToEndAsync();

        if (!p.WaitForExit(timeoutMs))
        {
            try { p.Kill(true); } catch { /* ignore */ }
            throw new TimeoutException($"esentutl.exe {args} timed out.");
        }

        return (p.ExitCode, outTask.Result, errTask.Result);
    }

    private static Dictionary<int, string> ReadIdMap(Session s, JET_DBID db)
    {
        var map = new Dictionary<int, string>();
        using var t = new Table(s, db, IdMapTable, OpenTableGrbit.ReadOnly);
        var cols = Api.GetColumnDictionary(s, t);
        if (!Api.TryMoveFirst(s, t)) return map;

        do
        {
            byte? type = Api.RetrieveColumnAsByte(s, t, cols["IdType"]);
            if (type == 3) continue; // user SIDs

            int? idx = Api.RetrieveColumnAsInt32(s, t, cols["IdIndex"]);
            byte[]? blob = Api.RetrieveColumn(s, t, cols["IdBlob"]);
            if (idx is null || blob is null) continue;

            map[idx.Value] = Encoding.Unicode.GetString(blob).TrimEnd('\0');
        } while (Api.TryMoveNext(s, t));

        return map;
    }

    // "Microsoft.Windows.Photos_2026.1_x64__8wekyb3d8bbwe" -> "Microsoft.Windows.Photos_8wekyb3d8bbwe"
    private static string? ToFamilyKey(string packageFullName)
    {
        var parts = packageFullName.Split('_');
        if (parts.Length < 4) return null;
        return parts[0] + "_" + parts[^1];
    }

    // Installed Store apps for the current user, with their display names (e.g. "Photos").
    private static Dictionary<string, string> LoadInstalledPackages()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!OperatingSystem.IsWindows()) return map;

        using var root = Registry.CurrentUser.OpenSubKey(PackagesKey);
        if (root is null) return map;

        foreach (var fullName in root.GetSubKeyNames())
        {
            var family = ToFamilyKey(fullName);
            if (family is null || map.ContainsKey(family)) continue;

            using var key = root.OpenSubKey(fullName);
            map[family] = ResolveDisplayName(key?.GetValue("DisplayName") as string, fullName);
        }
        return map;
    }

    private static string ResolveDisplayName(string? raw, string fullName)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            if (raw.StartsWith("@{") || raw.StartsWith("ms-resource:"))
            {
                var sb = new StringBuilder(512);
                if (SHLoadIndirectString(raw, sb, sb.Capacity, IntPtr.Zero) == 0 && sb.Length > 0)
                    return sb.ToString();
            }
            else
            {
                return raw;
            }
        }

        // Fallback: last segment of the package name ("Microsoft.Windows.Photos" -> "Photos")
        var pkg = fullName.Split('_')[0];
        var dot = pkg.LastIndexOf('.');
        return dot >= 0 && dot < pkg.Length - 1 ? pkg[(dot + 1)..] : pkg;
    }

    // Reads an integer column whether ESE stored it as 32-bit or 64-bit.
    private static long ReadInt(Session s, Table t, JET_COLUMNID col)
    {
        var bytes = Api.RetrieveColumn(s, t, col);
        if (bytes is null) return 0;
        return bytes.Length switch
        {
            8 => BitConverter.ToInt64(bytes, 0),
            4 => BitConverter.ToInt32(bytes, 0),
            2 => BitConverter.ToInt16(bytes, 0),
            1 => bytes[0],
            _ => 0
        };
    }

    private static double GetCyclesPerSecond()
    {
        int mhz = 2500;
        if (OperatingSystem.IsWindows())
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            if (key?.GetValue("~MHz") is int v && v > 0) mhz = v;
        }
        return mhz * 1_000_000d;
    }
}