using System.Runtime.Versioning;
using Microsoft.Win32;

namespace WindowsSystemManager.Infrastructure.Services.Window.Startup;

[SupportedOSPlatform("windows")]
public sealed class StartupStateWriter
{
    private const string ApprovedPath =
        @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    public void Set(string startupType, string location, string id, bool enabled)
    {
        string subKey = startupType switch
        {
            "Registry" when location.StartsWith("HKLM (32-bit)", StringComparison.Ordinal) => "Run32",
            "Registry" => "Run",
            "Folder" => "StartupFolder",
            _ => throw new NotSupportedException(
                "Store app startup tasks cannot be changed from this API yet.")
        };

        var data = new byte[12];

        if (enabled)
        {
            data[0] = 0x02;
        }
        else
        {
            data[0] = 0x03;
            BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(data, 4);
        }

        using RegistryKey key = Registry.CurrentUser.CreateSubKey(ApprovedPath + subKey, true);
        key.SetValue(id, data, RegistryValueKind.Binary);
    }
}