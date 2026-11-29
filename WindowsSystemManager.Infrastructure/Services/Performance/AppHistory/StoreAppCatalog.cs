// Project: WindowsSystemManager.Infrastructure
// Path:    Services/Performance/AppHistory/StoreAppCatalog.cs  (new file)
// Needs TargetFramework net10.0-windows10.0.19041.0 in the Infrastructure AND API projects.
// Run as Administrator. NOT compiled or tested here.
using Windows.Management.Deployment;

namespace WindowsSystemManager.Infrastructure.Services.Performance.AppHistory;

public sealed record StoreAppInfo(string FamilyName, string DisplayName);

public static class StoreAppCatalog
{
    public static IReadOnlyList<StoreAppInfo> Load()
    {
        var result = new List<StoreAppInfo>();
        var manager = new PackageManager();

        foreach (var package in manager.FindPackagesForUser(string.Empty))
        {
            try
            {
                if (package.IsFramework || package.IsResourcePackage) continue;

                var entries = package.GetAppListEntriesAsync().AsTask().GetAwaiter().GetResult();
                var entry = entries.FirstOrDefault();
                if (entry is null) continue; 

                var name = entry.DisplayInfo.DisplayName;
                if (string.IsNullOrWhiteSpace(name)) continue;

                result.Add(new StoreAppInfo(package.Id.FamilyName, name));
            }
            catch
            {

            }
        }

        return result
            .GroupBy(a => a.FamilyName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }
}