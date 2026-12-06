using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Network;

public sealed record LinuxWirelessInfo(string? Ssid, string? ConnectionType, int? SignalStrength);

public sealed class LinuxWirelessInfoReader
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ProcessTimeout = TimeSpan.FromSeconds(2);
    private static readonly Regex InterfaceName = new(@"^[A-Za-z0-9_.\-]{1,15}$", RegexOptions.Compiled);

    private readonly ILogger<LinuxWirelessInfoReader> _logger;
    private readonly ConcurrentDictionary<string, (DateTime At, LinuxWirelessInfo Info)> _cache = new();

    public LinuxWirelessInfoReader(ILogger<LinuxWirelessInfoReader> logger) => _logger = logger;

    public LinuxWirelessInfo Get(string name)
    {
        if (_cache.TryGetValue(name, out var cached) &&
            DateTime.UtcNow - cached.At < CacheDuration)
            return cached.Info;

        LinuxWirelessInfo info = Read(name);
        _cache[name] = (DateTime.UtcNow, info);
        return info;
    }

    private LinuxWirelessInfo Read(string name)
    {
        string? ssid = null;
        string? type = null;
        int? signal = null;

        string? output = InterfaceName.IsMatch(name) ? RunIw(name) : null;

        if (output is not null && !output.Contains("Not connected", StringComparison.OrdinalIgnoreCase))
        {
            double? frequency = null;
            string? txLine = null;
            string? rxLine = null;

            foreach (string raw in output.Split('\n'))
            {
                string line = raw.Trim();

                if (line.StartsWith("SSID:", StringComparison.Ordinal))
                {
                    ssid = line[5..].Trim();
                }
                else if (line.StartsWith("freq:", StringComparison.Ordinal))
                {
                    if (double.TryParse(line[5..].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double f))
                        frequency = f;
                }
                else if (line.StartsWith("signal:", StringComparison.Ordinal))
                {
                    string first = line[7..].Trim().Split(' ')[0];

                    if (double.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out double dbm))
                        signal = DbmToPercent(dbm);
                }
                else if (line.StartsWith("tx bitrate:", StringComparison.Ordinal))
                {
                    txLine = line;
                }
                else if (line.StartsWith("rx bitrate:", StringComparison.Ordinal))
                {
                    rxLine = line;
                }
            }

            type = MapPhyType(txLine ?? rxLine, frequency);
        }

        signal ??= ReadProcNetWirelessSignal(name);

        return new LinuxWirelessInfo(string.IsNullOrWhiteSpace(ssid) ? null : ssid, type, signal);
    }

    private string? RunIw(string name)
    {
        try
        {
            var startInfo = new ProcessStartInfo("iw")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            startInfo.ArgumentList.Add("dev");
            startInfo.ArgumentList.Add(name);
            startInfo.ArgumentList.Add("link");

            using Process? process = Process.Start(startInfo);
            if (process is null) return null;

            Task<string> output = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit(ProcessTimeout))
            {
                try { process.Kill(true); } catch (InvalidOperationException) { }
                return null;
            }

            return output.GetAwaiter().GetResult();
        }
        catch (Win32Exception)
        {
            _logger.LogDebug("'iw' is not installed; Wi-Fi SSID and PHY type are unavailable.");
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static string? MapPhyType(string? bitrateLine, double? frequencyMhz)
    {
        if (bitrateLine is not null)
        {
            if (bitrateLine.Contains("EHT-MCS", StringComparison.Ordinal)) return "802.11be";
            if (bitrateLine.Contains("HE-MCS", StringComparison.Ordinal)) return "802.11ax";
            if (bitrateLine.Contains("VHT-MCS", StringComparison.Ordinal)) return "802.11ac";
            if (bitrateLine.Contains("MCS", StringComparison.Ordinal)) return "802.11n";
        }

        if (frequencyMhz is double f)
            return f >= 5000 ? "802.11a" : "802.11g";

        return null;
    }

    private static int? ReadProcNetWirelessSignal(string name)
    {
        try
        {
            foreach (string line in File.ReadLines("/proc/net/wireless"))
            {
                int colon = line.IndexOf(':');

                if (colon <= 0 || line[..colon].Trim() != name)
                    continue;

                string[] f = line[(colon + 1)..].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

                if (f.Length < 3) return null;

                if (TryParseNumber(f[2], out double level) && level is < 0 and > -120)
                    return DbmToPercent(level);

                if (TryParseNumber(f[1], out double link))
                    return (int)Math.Clamp(link / 70.0 * 100.0, 0, 100);

                return null;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return null;
    }

    private static bool TryParseNumber(string text, out double value) =>
        double.TryParse(text.TrimEnd('.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static int DbmToPercent(double dbm) =>
        (int)Math.Clamp(2 * (dbm + 100), 0, 100);
}