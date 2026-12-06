#if WINDOWS
using Windows.Management.Deployment;
#endif

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.AppHistory;

public sealed record StoreAppInfo(
    string FamilyName,
    string DisplayName,
    string Publisher = "",
    string AppUserModelId = "");

public static class StoreAppCatalog
{
    private static string ExtractPublisher(string? subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
            return "";

        var match = System.Text.RegularExpressions.Regex.Match(
            subject,
            "CN=(?:\"([^\"]+)\"|([^,]+))");

        if (!match.Success)
            return subject;

        return (match.Groups[1].Success
            ? match.Groups[1].Value
            : match.Groups[2].Value).Trim();
    }


    public static IReadOnlyList<StoreAppInfo> Load()
    {
#if WINDOWS


    var result = new List<StoreAppInfo>();
    var manager = new PackageManager();

    try
    {
        var packages = manager.FindPackagesForUser(string.Empty).ToList();


        foreach (var package in packages)
        {
            try
            {
                if (package.IsFramework || package.IsResourcePackage)
                    continue;

                var entries = package.GetAppListEntriesAsync()
                    .AsTask()
                    .GetAwaiter()
                    .GetResult();

                var entry = entries.FirstOrDefault();

                if (entry is null)
                    continue;

                var name = entry.DisplayInfo.DisplayName;

                if (string.IsNullOrWhiteSpace(name))
                    continue;

                result.Add(new StoreAppInfo(
                    package.Id.FamilyName,
                    name,
                    ExtractPublisher(package.Id.Publisher),
                    entry.AppUserModelId ?? ""));

                Console.WriteLine($"APP FOUND: {name}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"PACKAGE ERROR: {ex}");
            }
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"PACKAGE ENUMERATION ERROR: {ex}");
    }


    return result
        .GroupBy(a => a.FamilyName, StringComparer.OrdinalIgnoreCase)
        .Select(g => g.First())
        .ToList();
#else
  
        return Array.Empty<StoreAppInfo>();
#endif
    }

}
