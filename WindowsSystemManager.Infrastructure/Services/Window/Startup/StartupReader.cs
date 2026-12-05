// Project: WindowsSystemManager.Infrastructure
// Path:    Services/Startup/StartupReader.cs  (new file)
// Reads the same places Task Manager's Startup tab uses:
//   - registry Run keys (current user, all users, 32-bit apps)
//   - the two Startup folders
//   - the "StartupApproved" keys, which hold the Enabled/Disabled switch
// No Administrator rights needed. NOT compiled or tested here.
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using WindowsSystemManager.Application.DTOs.Startup;
using WindowsSystemManager.Infrastructure.Services.Window.Performance.AppHistory;

namespace WindowsSystemManager.Infrastructure.Services.Window.Startup;

public sealed class StartupReader
{
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    public List<StartupItemDto> Read()
    {
        var items = new List<StartupItemDto>();

        if (!OperatingSystem.IsWindows()) return items;

        // (hive, view, label used for display, StartupApproved subkey name)
        ReadRunKey(items, RegistryHive.CurrentUser, RegistryView.Registry64, "HKCU", "Run");
        ReadRunKey(items, RegistryHive.LocalMachine, RegistryView.Registry64, "HKLM", "Run");
        ReadRunKey(items, RegistryHive.LocalMachine, RegistryView.Registry32, "HKLM (32-bit)", "Run32");

        ReadFolder(items, Environment.GetFolderPath(Environment.SpecialFolder.Startup));
        ReadFolder(items, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));

        ReadStoreAppTasks(items);

        // Startup impact:
        //   Disabled entries            -> "None"
        //   Enabled, found in boot data -> High / Medium / Low
        //   Enabled, not found          -> "Not measured" (has not run at a boot yet, or no .exe to match)
        var usage = StartupImpactReader.Load();

        foreach (var item in items)
        {
            if (item.Status == "Disabled")
            {
                item.StartupImpact = "None";
                continue;
            }

            var exe = ExtractExePath(item.Command);
            string? key = null;
            try { key = exe is null ? null : Path.GetFullPath(exe); } catch { /* bad path */ }

            item.StartupImpact = key is not null && usage.TryGetValue(key, out var u)
                ? StartupImpactReader.Classify(u)
                : "Not measured";
        }

        return items
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // ---------- registry Run keys ----------
    private static void ReadRunKey(List<StartupItemDto> items, RegistryHive hive, RegistryView view,
                                   string label, string approvedName)
    {
        if (!OperatingSystem.IsWindows()) return;

        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var run = baseKey.OpenSubKey(RunPath);
            if (run is null) return;

            foreach (var valueName in run.GetValueNames())
            {
                var command = run.GetValue(valueName) as string ?? "";
                if (string.IsNullOrWhiteSpace(command)) continue;

                var exe = ExtractExePath(command);
                var info = GetFileInfo(exe);

                items.Add(new StartupItemDto
                {
                    Name = !string.IsNullOrWhiteSpace(info.Description) ? info.Description : valueName,
                    Publisher = info.Company,
                    Status = IsEnabled(approvedName, valueName) ? "Enabled" : "Disabled",
                    StartupImpact = "Not measured",
                    StartupType = "Registry",
                    Command = command,
                    Location = $@"{label}\{RunPath}"
                });
            }
        }
        catch
        {
            // Key not readable: skip it.
        }
    }

    // ---------- Startup folders ----------
    private static void ReadFolder(List<StartupItemDto> items, string folder)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;

        foreach (var file in Directory.EnumerateFiles(folder))
        {
            var fileName = Path.GetFileName(file);
            if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;

            string? target = file;
            string command = file;

            if (file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var (t, args) = ResolveShortcut(file);
                if (t is not null)
                {
                    target = t;
                    command = string.IsNullOrWhiteSpace(args) ? t : $"\"{t}\" {args}";
                }
            }

            var info = GetFileInfo(target);

            items.Add(new StartupItemDto
            {
                Name = !string.IsNullOrWhiteSpace(info.Description)
                    ? info.Description
                    : Path.GetFileNameWithoutExtension(file),
                Publisher = info.Company,
                Status = IsEnabled("StartupFolder", fileName) ? "Enabled" : "Disabled",
                StartupImpact = "Not measured",
                StartupType = "Folder",
                Command = command,
                Location = folder
            });
        }
    }

    // ---------- Store (UWP) app startup tasks, e.g. Phone Link ----------
    // Windows keeps their on/off state at:
    //   HKCU\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\
    //        AppModel\SystemAppData\<PackageFamilyName>\<TaskId>\State   (DWORD)
    // State: 0 Disabled, 1 DisabledByUser, 2 Enabled, 3 DisabledByPolicy, 4 EnabledByPolicy.
    private const string StoreTasksPath =
        @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData";

    private static void ReadStoreAppTasks(List<StartupItemDto> items)
    {
        if (!OperatingSystem.IsWindows()) return;

        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(StoreTasksPath);
            if (root is null) return;

            var apps = StoreAppCatalog.Load()
                .ToDictionary(a => a.FamilyName, StringComparer.OrdinalIgnoreCase);

            foreach (var family in root.GetSubKeyNames())
            {
                // Only visible Store apps; ignores other data stored under the same key.
                if (!apps.TryGetValue(family, out var app)) continue;

                using var familyKey = root.OpenSubKey(family);
                if (familyKey is null) continue;

                foreach (var taskId in familyKey.GetSubKeyNames())
                {
                    using var taskKey = familyKey.OpenSubKey(taskId);
                    if (taskKey?.GetValue("State") is not int state) continue;

                    items.Add(new StartupItemDto
                    {
                        Name = app.DisplayName,
                        Publisher = app.Publisher,
                        Status = state is 2 or 4 ? "Enabled" : "Disabled",
                        StartupImpact = "Not measured",
                        StartupType = "Store app",
                        Command = string.IsNullOrEmpty(app.AppUserModelId)
                            ? ""
                            : $@"shell:AppsFolder\{app.AppUserModelId}",
                        Location = $@"HKCU\{StoreTasksPath}\{family}\{taskId}"
                    });
                }
            }
        }
        catch
        {
            // Registry or package list not readable: skip Store app tasks.
        }
    }

    // ---------- Enabled / Disabled ----------
    // StartupApproved values are binary. The first byte holds the switch:
    // 02 / 06 = enabled, 03 / 07 = disabled (bit 0 set = disabled). No entry = enabled.
    // Task Manager writes to the current-user key first, so that one wins.
    private static bool IsEnabled(string approvedSubKey, string valueName)
    {
        if (!OperatingSystem.IsWindows()) return true;

        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                using var key = baseKey.OpenSubKey(ApprovedPath + approvedSubKey);
                if (key?.GetValue(valueName) is byte[] data && data.Length > 0)
                    return (data[0] & 1) == 0;
            }
            catch { /* ignore and try the next hive */ }
        }
        return true;
    }

    // ---------- helpers ----------
    private static (string Description, string Company) GetFileInfo(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return ("", "");
        try
        {
            var v = FileVersionInfo.GetVersionInfo(path);
            return (v.FileDescription?.Trim() ?? "", v.CompanyName?.Trim() ?? "");
        }
        catch { return ("", ""); }
    }

    // Finds the .exe inside a command line such as:
    //   "C:\Program Files\App\app.exe" --background
    //   C:\Windows\system32\SecurityHealthSystray.exe
    private static string? ExtractExePath(string command)
    {
        var cmd = Environment.ExpandEnvironmentVariables(command.Trim());
        if (cmd.Length == 0) return null;

        if (cmd[0] == '"')
        {
            int end = cmd.IndexOf('"', 1);
            if (end > 1) cmd = cmd[1..end];
            return File.Exists(cmd) ? cmd : null;
        }

        if (File.Exists(cmd)) return cmd;

        // Unquoted path followed by arguments: try the longest prefix that exists.
        var parts = cmd.Split(' ');
        for (int i = parts.Length - 1; i >= 1; i--)
        {
            var candidate = string.Join(' ', parts.Take(i));
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    // Reads a .lnk shortcut through the built-in Windows scripting object.
    private static (string? Target, string? Arguments) ResolveShortcut(string lnkPath)
    {
        object? shell = null;
        object? shortcut = null;
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null) return (null, null);

            shell = Activator.CreateInstance(type);
            dynamic sh = shell!;
            shortcut = sh.CreateShortcut(lnkPath);
            dynamic sc = shortcut!;

            string target = sc.TargetPath;
            string args = sc.Arguments;
            return (string.IsNullOrWhiteSpace(target) ? null : target, args);
        }
        catch
        {
            return (null, null);
        }
        finally
        {
            if (shortcut is not null && Marshal.IsComObject(shortcut)) Marshal.FinalReleaseComObject(shortcut);
            if (shell is not null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
        }
    }
}