
using WindowsSystemManager.Application.DTOs.Startup;
using WindowsSystemManager.Application.Interfaces.Startup;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Startup;

public sealed class LinuxStartupService : IStartupService
{
    private readonly LinuxStartupStateWriter _writer;

    public LinuxStartupService(LinuxStartupStateWriter writer)
    {
        _writer = writer;
    }

    public Task SetStartupEnabledAsync(
        string id,
        string startupType,
        string location,
        bool enabled,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        _writer.Set(location, enabled);

        return Task.CompletedTask;
    }

    public Task<List<StartupItemDto>> GetStartupItems(CancellationToken ct = default)
    {
        string? configHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        if (string.IsNullOrEmpty(configHome))
        {
            configHome = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        }

        string? configDirs = Environment.GetEnvironmentVariable("XDG_CONFIG_DIRS");
        if (string.IsNullOrEmpty(configDirs)) configDirs = "/etc/xdg";

        // Lowest priority first, so the user's own file overrides the system one
        var folders = configDirs
            .Split(':', StringSplitOptions.RemoveEmptyEntries)
            .Reverse()
            .Select(d => (Path: Path.Combine(d, "autostart"), Type: "System"))
            .Append((Path: Path.Combine(configHome, "autostart"), Type: "User"));

        var entries = new Dictionary<string, (Dictionary<string, string> Values, string Type, string Path)>();

        foreach (var folder in folders)
        {
            if (!Directory.Exists(folder.Path)) continue;

            foreach (string file in Directory.EnumerateFiles(folder.Path, "*.desktop"))
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    string key = Path.GetFileName(file);
                    var values = ReadDesktopEntry(file);

                    if (entries.TryGetValue(key, out var older))
                    {
                        var merged = new Dictionary<string, string>(older.Values);
                        foreach (var pair in values) merged[pair.Key] = pair.Value;
                        values = merged;
                    }

                    entries[key] = (values, folder.Type, file);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        var items = entries.Select(e =>
        {
            var v = e.Value.Values;
            bool disabled =
                IsValue(v, "Hidden", "true") ||
                IsValue(v, "X-GNOME-Autostart-enabled", "false");

            return new StartupItemDto
            {
                Id = e.Key,
                Name = v.GetValueOrDefault("Name") ?? Path.GetFileNameWithoutExtension(e.Key),
                Publisher = "",
                Status = disabled ? "Disabled" : "Enabled",
                StartupImpact = "Not measured",
                StartupType = e.Value.Type,
                Command = v.GetValueOrDefault("Exec", ""),
                Location = e.Value.Path
            };
        })
        .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
        .ToList();

        return Task.FromResult(items);
    }

    private static bool IsValue(Dictionary<string, string> values, string key, string expected) =>
        values.TryGetValue(key, out var value) &&
        value.Equals(expected, StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, string> ReadDesktopEntry(string file)
    {
        var values = new Dictionary<string, string>();
        bool inEntry = false;

        foreach (string raw in File.ReadLines(file))
        {
            string line = raw.Trim();

            if (line.StartsWith('['))
            {
                inEntry = line == "[Desktop Entry]";
                continue;
            }

            if (!inEntry || line.StartsWith('#')) continue;

            int equals = line.IndexOf('=');
            if (equals > 0)
                values[line[..equals].Trim()] = line[(equals + 1)..].Trim();
        }

        return values;
    }
}
