
using System.Management;
using System.IO;

namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Disk;

public sealed class DiskHardwareInfoService
{
    public List<DiskHardwareInfo> GetDisks()
    {
        var disks = new List<DiskHardwareInfo>();
        using var searcher = new ManagementObjectSearcher("SELECT Index, Model, Size, DeviceID FROM Win32_DiskDrive");
        foreach (ManagementObject disk in searcher.Get())
        {
            int number = Convert.ToInt32(disk["Index"]);
            long capacity = disk["Size"] == null ? 0 : Convert.ToInt64(disk["Size"]);
            var driveLetters = GetDriveLetters(number);
            long formattedBytes = 0;
            foreach (string letter in driveLetters)
            {
                try
                {
                    var drive = new DriveInfo(letter);
                    if (drive.IsReady)
                        formattedBytes += drive.TotalSize;
                }
                catch
                {
                }
            }
            string windowsDrive = Path.GetPathRoot(Environment.SystemDirectory)?.TrimEnd('\\') ?? string.Empty;
            bool isSystemDisk = driveLetters.Any(x => string.Equals(x.TrimEnd('\\'), windowsDrive, StringComparison.OrdinalIgnoreCase));
            bool hasPageFile = HasPageFile(driveLetters);
            disks.Add(new DiskHardwareInfo
            {
                DiskNumber = number,
                Name = $"Disk {number} ({(driveLetters.Count == 0 ? "No drive letter" : string.Join(" ", driveLetters))})",
                Model = disk["Model"]?.ToString()?.Trim() ?? "Unknown",
                DriveLetters = driveLetters,
                Type = GetMediaType(number),
                CapacityGB = Math.Round(capacity / 1024d / 1024d / 1024d, 2),
                FormattedGB = Math.Round(formattedBytes / 1024d / 1024d / 1024d, 2),
                IsSystemDisk = isSystemDisk,
                HasPageFile = hasPageFile
            });
        }
        return disks.OrderBy(x => x.DiskNumber).ToList();
    }

    private static List<string> GetDriveLetters(int diskNumber)
    {
        var letters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var partitionSearcher = new ManagementObjectSearcher("SELECT DeviceID, DiskIndex FROM Win32_DiskPartition");
        foreach (ManagementObject partition in partitionSearcher.Get())
        {
            if (Convert.ToInt32(partition["DiskIndex"]) != diskNumber)
                continue;
            string partitionId = partition["DeviceID"]?.ToString() ?? string.Empty;
            string escapedId = partitionId.Replace("\\", "\\\\").Replace("'", "\\'");
            using var logicalSearcher = new ManagementObjectSearcher($"ASSOCIATORS OF {{Win32_DiskPartition.DeviceID='{escapedId}'}} WHERE AssocClass=Win32_LogicalDiskToPartition");
            foreach (ManagementObject logical in logicalSearcher.Get())
            {
                string? device = logical["DeviceID"]?.ToString();
                if (!string.IsNullOrWhiteSpace(device))
                    letters.Add(device + "\\");
            }
        }
        return letters.OrderBy(x => x).ToList();
    }

    private static bool HasPageFile(List<string> driveLetters)
    {
        using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_PageFileUsage");
        foreach (ManagementObject pageFile in searcher.Get())
        {
            string? name = pageFile["Name"]?.ToString();
            if (string.IsNullOrWhiteSpace(name))
                continue;
            string root = Path.GetPathRoot(name) ?? string.Empty;
            if (driveLetters.Any(x => string.Equals(x, root, StringComparison.OrdinalIgnoreCase)))
                return true;
        }
        return false;
    }

    private static string GetMediaType(int diskNumber)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT DeviceId, MediaType FROM MSFT_PhysicalDisk");
            foreach (ManagementObject disk in searcher.Get())
            {
                if (Convert.ToInt32(disk["DeviceId"]) != diskNumber)
                    continue;
                return Convert.ToInt32(disk["MediaType"]) switch
                {
                    3 => "HDD",
                    4 => "SSD",
                    5 => "SCM",
                    _ => "Unknown"
                };
            }
        }
        catch
        {
        }
        return "Unknown";
    }
}

public sealed class DiskHardwareInfo
{
    public int DiskNumber { get; set; }
    public string Name { get; set; } = "Unknown";
    public string Model { get; set; } = "Unknown";
    public List<string> DriveLetters { get; set; } = new();
    public string Type { get; set; } = "Unknown";
    public double CapacityGB { get; set; }
    public double FormattedGB { get; set; }
    public bool IsSystemDisk { get; set; }
    public bool HasPageFile { get; set; }
}
