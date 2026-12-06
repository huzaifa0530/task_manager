using System.Globalization;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance;

internal static class LinuxSysfs
{
    public static string? ReadText(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path).Trim() : null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    public static long? ReadLong(string path) =>
        long.TryParse(ReadText(path), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v)
            ? v
            : null;

    public static string? ResolveLinkPath(string path)
    {
        try { return new DirectoryInfo(path).ResolveLinkTarget(true)?.FullName; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    public static string? ResolveLinkName(string path)
    {
        string? target = ResolveLinkPath(path);
        return target is null ? null : Path.GetFileName(target.TrimEnd('/'));
    }
}