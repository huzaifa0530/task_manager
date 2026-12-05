using System.Diagnostics;
using WindowsSystemManager.Application.DTOs.Services;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Services;

public sealed class LinuxServiceReader
{
    public async Task<List<ServiceDto>> ReadAsync(CancellationToken ct)
    {
        var startInfo = new ProcessStartInfo("systemctl")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        foreach (string argument in new[]
        {
            "show", "*.service", "--all", "--no-pager",
            "--property=Id,Description,ActiveState,MainPID,Slice"
        })
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start systemctl.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            Task<string> output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            Task<string> error = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);

            if (process.ExitCode != 0)
                throw new InvalidOperationException($"systemctl failed: {(await error).Trim()}");

            return Parse(await output);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            ct.ThrowIfCancellationRequested();
            throw new TimeoutException("systemctl did not answer within 10 seconds.");
        }
    }

    public static List<ServiceDto> Parse(string output)
    {
        var list = new List<ServiceDto>();
        var unit = new Dictionary<string, string>();

        foreach (string line in output.Split('\n').Append(""))
        {
            if (line.Length > 0)
            {
                int equals = line.IndexOf('=');
                if (equals > 0) unit[line[..equals]] = line[(equals + 1)..].TrimEnd('\r');
                continue;
            }

            if (unit.TryGetValue("Id", out var id))
            {
                int? pid = int.TryParse(unit.GetValueOrDefault("MainPID"), out int p) && p > 0 ? p : null;

                list.Add(new ServiceDto
                {
                    Name = id.EndsWith(".service", StringComparison.Ordinal) ? id[..^8] : id,
                    Pid = pid,
                    Description = unit.GetValueOrDefault("Description", ""),
                    Status = unit.GetValueOrDefault("ActiveState") switch
                    {
                        "active" or "reloading" => "Running",
                        "activating" => "Start Pending",
                        "deactivating" => "Stop Pending",
                        _ => "Stopped"
                    },
                    Group = unit.GetValueOrDefault("Slice", "")
                });
            }

            unit.Clear();
        }

        return list.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
}