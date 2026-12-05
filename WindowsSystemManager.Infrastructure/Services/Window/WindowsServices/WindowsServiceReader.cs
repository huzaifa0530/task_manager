// Project: WindowsSystemManager.Infrastructure
// Path:    Services/WindowsServices/WindowsServiceReader.cs  (new file)
// Uses WMI (System.Management), which your project already references. No Administrator rights needed.
// NOT compiled or tested here.
using System.Management;
using System.Text.RegularExpressions;
using WindowsSystemManager.Application.DTOs.Services;

namespace WindowsSystemManager.Infrastructure.Services.Window.WindowsServices;

public sealed class WindowsServiceReader
{
    // "C:\Windows\system32\svchost.exe -k LocalServiceNetworkRestricted -p"  ->  LocalServiceNetworkRestricted
    private static readonly Regex GroupRegex =
        new(@"-k\s+""?([^\s""]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public List<ServiceDto> Read()
    {
        var list = new List<ServiceDto>();

        using var searcher = new ManagementObjectSearcher(
            "SELECT Name, DisplayName, State, ProcessId, PathName FROM Win32_Service");
        using var results = searcher.Get();

        foreach (ManagementBaseObject item in results)
        {
            using (item)
            {
                var name = item["Name"] as string ?? "";
                var display = item["DisplayName"] as string ?? "";
                var state = item["State"] as string ?? "";
                var path = item["PathName"] as string ?? "";

                int? pid = null;
                if (item["ProcessId"] is not null)
                {
                    int p = Convert.ToInt32(item["ProcessId"]);
                    if (p > 0) pid = p;
                }

                var match = GroupRegex.Match(path);

                list.Add(new ServiceDto
                {
                    Name = name,
                    Pid = pid,
                    Description = display,
                    Status = state,
                    Group = match.Success ? match.Groups[1].Value : ""
                });
            }
        }

        // Task Manager sorts by name by default
        return list.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
}