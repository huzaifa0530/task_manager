namespace WindowsSystemManager.Infrastructure.Services.Linux.Startup;

public sealed class LinuxStartupStateWriter
{
    public void Set(string location, bool enabled)
    {
        string configHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } x
            ? x
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");

        string configDirs = Environment.GetEnvironmentVariable("XDG_CONFIG_DIRS") is { Length: > 0 } d
            ? d
            : "/etc/xdg";

        string userDir = Path.GetFullPath(Path.Combine(configHome, "autostart"));

        var allowed = configDirs
            .Split(':', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => Path.GetFullPath(Path.Combine(p, "autostart")))
            .Append(userDir)
            .ToHashSet(StringComparer.Ordinal);

        string source = Path.GetFullPath(location);
        string fileName = Path.GetFileName(source);

        if (!fileName.EndsWith(".desktop", StringComparison.Ordinal) ||
            !allowed.Contains(Path.GetDirectoryName(source)!) ||
            !File.Exists(source))
            throw new ArgumentException("Startup item not found.");

        Directory.CreateDirectory(userDir);

        string target = Path.Combine(userDir, fileName);
        string[] lines = File.ReadAllLines(File.Exists(target) ? target : source);

        File.WriteAllLines(target, Apply(lines, enabled));
    }

    private static List<string> Apply(string[] lines, bool enabled)
    {
        string newLine = $"X-GNOME-Autostart-enabled={(enabled ? "true" : "false")}";
        var output = new List<string>();
        bool inEntry = false, inserted = false;

        foreach (string raw in lines)
        {
            string line = raw.Trim();

            if (line.StartsWith('['))
            {
                if (inEntry && !inserted) { output.Add(newLine); inserted = true; }
                inEntry = line == "[Desktop Entry]";
                output.Add(raw);
                continue;
            }

            if (inEntry)
            {
                int eq = line.IndexOf('=');
                string key = eq > 0 ? line[..eq].Trim() : string.Empty;

                if (key is "Hidden" or "X-GNOME-Autostart-enabled")
                    continue;  
            }

            output.Add(raw);
        }

        if (inEntry && !inserted)
            output.Add(newLine);

        return output;
    }
}