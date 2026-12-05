
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using WindowsSystemManager.Application.DTOs.Detail;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Memory;

namespace WindowsSystemManager.Infrastructure.Services.Window.Processes.Detail;

public sealed class ProcessDetailsReader
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint TokenQuery = 0x0008;
    private const int TokenUserClass = 1;
    private const int TokenVirtualizationAllowedClass = 23;
    private const int TokenVirtualizationEnabledClass = 24;
    private const int SystemProcessInformationClass = 5;
    private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);
    private const uint GwOwner = 4;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);

    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr process, uint desiredAccess, out IntPtr token);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(IntPtr token, int infoClass, IntPtr info, int length, out int returnLength);

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int infoClass, IntPtr buffer, int length, out int returnLength);

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsHungAppWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

    private static readonly HashSet<string> NamesWithoutExe =
        new(StringComparer.OrdinalIgnoreCase) { "System", "Registry", "Memory Compression", "Secure System" };

    private sealed record StaticInfo(string Name, string UserName, string Uac);

    private readonly ProcessMemoryMonitor _memory; 
    private readonly Dictionary<string, string> _sidNames = new();

    private Dictionary<(int, long), StaticInfo> _static = new();
    private Dictionary<(int, long), (long Ticks, long Stamp)> _previous = new();

    public ProcessDetailsReader(ProcessMemoryMonitor memory) => _memory = memory;

    public List<ProcessDetailDto> Read()
    {
        long now = Stopwatch.GetTimestamp();
        var hungPids = GetHungPids();
        var privateSets = ReadPrivateWorkingSets();

        var newStatic = new Dictionary<(int, long), StaticInfo>();
        var newPrevious = new Dictionary<(int, long), (long Ticks, long Stamp)>();
        var rows = new List<(ProcessDetailDto Dto, double Cpu)>();

        double totalCpu = 0;
        ProcessDetailDto? idle = null;

        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    var row = Build(process, now, hungPids, privateSets, newStatic, newPrevious);
                    rows.Add(row);

                    if (row.Dto.ProcessId == 0) idle = row.Dto;
                    else totalCpu += row.Cpu;
                }
                catch
                {
                }
            }
        }

        if (idle is not null)
            idle.CpuPercent = FormatCpu(Math.Clamp(100 - totalCpu, 0, 100));

        _static = newStatic;
        _previous = newPrevious;

        return rows
            .Select(r => r.Dto)
            .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private (ProcessDetailDto Dto, double Cpu) Build(
        Process process, long now, HashSet<int> hungPids, Dictionary<int, long>? privateSets,
        Dictionary<(int, long), StaticInfo> newStatic,
        Dictionary<(int, long), (long Ticks, long Stamp)> newPrevious)
    {
        int pid = process.Id;
        IntPtr handle = pid == 0 ? IntPtr.Zero : OpenProcess(ProcessQueryLimitedInformation, false, pid);

        try
        {
            long created = 0, kernel = 0, user = 0;
            bool haveTimes = handle != IntPtr.Zero &&
                             GetProcessTimes(handle, out created, out _, out kernel, out user);

            var key = (pid, created);

            if (!_static.TryGetValue(key, out var info))
                info = BuildStatic(handle, pid, process.ProcessName);
            newStatic[key] = info;

            long totalTicks = kernel + user; 
            double cpu = 0;
            if (haveTimes)
            {
                if (_previous.TryGetValue(key, out var prev))
                {
                    double elapsedSeconds = (now - prev.Stamp) / (double)Stopwatch.Frequency;
                    if (elapsedSeconds > 0)
                        cpu = (totalTicks - prev.Ticks) / 1e7 / elapsedSeconds / Environment.ProcessorCount * 100.0;
                }
                newPrevious[key] = (totalTicks, now);
            }
            cpu = Math.Clamp(cpu, 0, 100);


            long memoryBytes = 0;
            if (pid != 0)
            {
                if (privateSets is not null && privateSets.TryGetValue(pid, out var ws))
                {
                    memoryBytes = ws;
                }
                else
                {
                    try { memoryBytes = (long)_memory.GetPrivateWorkingSet(pid); }
                    catch { /* protected process */ }
                }
            }

            string status = "Running";
            if (hungPids.Contains(pid)) status = "Not responding";
            else if (pid != 0 && IsSuspended(process)) status = "Suspended";

            var dto = new ProcessDetailDto
            {
                Name = info.Name,
                ProcessId = pid,
                Status = status,
                UserName = info.UserName,
                CpuPercent = FormatCpu(cpu),
                MemoryKB = (memoryBytes / 1024).ToString("N0", CultureInfo.InvariantCulture) + " K",
                UacVirtualization = info.Uac
            };

            return (dto, cpu);
        }
        finally
        {
            if (handle != IntPtr.Zero) CloseHandle(handle);
        }
    }


    private StaticInfo BuildStatic(IntPtr handle, int pid, string processName)
    {
        string path = handle != IntPtr.Zero ? GetImagePath(handle) : "";
        string name = path.Length > 0 ? System.IO.Path.GetFileName(path) : FallbackName(pid, processName);

        string userName = pid is 0 or 4 ? "SYSTEM" : "";
        string uac = "";

        if (handle != IntPtr.Zero && OpenProcessToken(handle, TokenQuery, out var token))
        {
            try
            {
                var u = GetUserName(token);
                if (u.Length > 0) userName = u;

                bool? allowed = ReadTokenFlag(token, TokenVirtualizationAllowedClass);
                if (allowed == false) uac = "Not allowed";
                else if (allowed == true)
                    uac = ReadTokenFlag(token, TokenVirtualizationEnabledClass) == true ? "Enabled" : "Disabled";
            }
            finally
            {
                CloseHandle(token);
            }
        }

        return new StaticInfo(name, userName, uac);
    }

    private static string FallbackName(int pid, string processName)
    {
        if (pid == 0) return "System Idle Process";
        return NamesWithoutExe.Contains(processName) ? processName : processName + ".exe";
    }

    private static string GetImagePath(IntPtr handle)
    {
        var sb = new StringBuilder(1024);
        int size = sb.Capacity;
        return QueryFullProcessImageName(handle, 0, sb, ref size) ? sb.ToString(0, size) : "";
    }

  
    private static Dictionary<int, long>? ReadPrivateWorkingSets()
    {
        try
        {
            var map = QueryProcessList();
            if (map is null) return null;

            if (!map.TryGetValue(Environment.ProcessId, out long own) ||
                own <= 0 || own > Environment.WorkingSet * 2)
                return null;

            return map;
        }
        catch
        {
            return null;
        }
    }

    private static Dictionary<int, long>? QueryProcessList()
    {
        if (IntPtr.Size != 8) return null;

        int size = 1 << 20;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                int status = NtQuerySystemInformation(SystemProcessInformationClass, buffer, size, out int needed);

                if (status == StatusInfoLengthMismatch)
                {
                    size = Math.Max(size * 2, needed + 65536);
                    continue;
                }
                if (status != 0) return null;

                var map = new Dictionary<int, long>();
                long offset = 0;
                while (true)
                {
                    IntPtr entry = IntPtr.Add(buffer, (int)offset);

                    uint next = (uint)Marshal.ReadInt32(entry, 0);
                    long privateWorkingSet = Marshal.ReadInt64(entry, 8);  
                    long pid = Marshal.ReadInt64(entry, 80);               

                    map[(int)pid] = privateWorkingSet;

                    if (next == 0) break;
                    offset += next;
                }
                return map;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        return null;
    }


    private string GetUserName(IntPtr token)
    {
        GetTokenInformation(token, TokenUserClass, IntPtr.Zero, 0, out int needed);
        if (needed <= 0) return "";

        IntPtr buffer = Marshal.AllocHGlobal(needed);
        try
        {
            if (!GetTokenInformation(token, TokenUserClass, buffer, needed, out _)) return "";

            var sid = new SecurityIdentifier(Marshal.ReadIntPtr(buffer));
            string sidText = sid.Value;

            if (_sidNames.TryGetValue(sidText, out var cached)) return cached;

            string name;
            try
            {
                name = ((NTAccount)sid.Translate(typeof(NTAccount))).Value;
                int slash = name.LastIndexOf('\\');
                if (slash >= 0) name = name[(slash + 1)..];                
            }
            catch
            {
                name = sidText;
            }

            _sidNames[sidText] = name;
            return name;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static bool? ReadTokenFlag(IntPtr token, int infoClass)
    {
        IntPtr buffer = Marshal.AllocHGlobal(4);
        try
        {
            if (!GetTokenInformation(token, infoClass, buffer, 4, out _)) return null;
            return Marshal.ReadInt32(buffer) != 0;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static HashSet<int> GetHungPids()
    {
        var set = new HashSet<int>();
        EnumWindows((hwnd, _) =>
        {
            try
            {
                if (IsWindowVisible(hwnd) &&
                    GetWindow(hwnd, GwOwner) == IntPtr.Zero &&
                    IsHungAppWindow(hwnd))
                {
                    GetWindowThreadProcessId(hwnd, out uint pid);
                    set.Add((int)pid);
                }
            }
            catch { /* ignore */ }
            return true;
        }, IntPtr.Zero);
        return set;
    }

    private static bool IsSuspended(Process process)
    {
        try
        {
            if (process.SessionId == 0) return false;

            var threads = process.Threads;
            if (threads.Count == 0) return false;

            foreach (ProcessThread thread in threads)
            {
                if (thread.ThreadState != System.Diagnostics.ThreadState.Wait ||
                    thread.WaitReason != ThreadWaitReason.Suspended)
                    return false;
            }
            return true;
        }
        catch
        {
            return false;
        }
    }


    private static string FormatCpu(double percent) =>
        ((int)Math.Round(percent)).ToString("00", CultureInfo.InvariantCulture);
}