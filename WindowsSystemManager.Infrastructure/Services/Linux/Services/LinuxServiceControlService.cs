
using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using WindowsSystemManager.Application.DTOs.Services;
using WindowsSystemManager.Application.Interfaces.Services;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Services;

public sealed class LinuxServiceControlService : IServiceControlService
{
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(60);

    public async Task<ServiceActionResult> GetCurrent(
        string name,
        CancellationToken ct = default)
    {
        if (!IsValidName(name))
            return new(ServiceActionError.InvalidName, "Invalid service name.");

        try
        {
            var result = await RunSystemctl(
                new[] { "show", name, "--no-page", "--property=Id,Description,ActiveState,MainPID,Unit" },
                ct);

            if (result.ExitCode != 0)
                return new(ServiceActionError.NotFound, "Linux service was not found.");

            var properties = ParseProperties(result.Output);

            if (!properties.ContainsKey("Id"))
                return new(ServiceActionError.NotFound, "Linux service was not found.");

            return new(
                ServiceActionError.None,
                "OK",
                CreateDto(properties));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (TimeoutException)
        {
            return new(ServiceActionError.Timeout, "Linux service query timed out.");
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    public async Task<ServiceActionResult> Execute(
        string name,
        ServiceAction action,
        CancellationToken ct = default)
    {
        var before = await GetCurrent(name, ct);

        if (before.Error != ServiceActionError.None)
            return before;

        string command = action switch
        {
            ServiceAction.Start => "start",
            ServiceAction.Stop => "stop",
            ServiceAction.Restart => "restart",
            _ => ""
        };

        if (string.IsNullOrEmpty(command))
            return new(ServiceActionError.Failed, "Unsupported service action.");

        try
        {
            var result = await RunSystemctl(new[] { command, name }, ct);

            if (result.ExitCode != 0)
            {
                if (result.Error.Contains("Access denied", StringComparison.OrdinalIgnoreCase) ||
                    result.Error.Contains("authentication", StringComparison.OrdinalIgnoreCase))
                    return new(ServiceActionError.AccessDenied, "Permission denied. Root privileges may be required.");

                return new(ServiceActionError.Failed, result.Error.Trim());
            }

            return await GetCurrent(name, ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (TimeoutException)
        {
            return new(ServiceActionError.Timeout, "Linux service operation timed out.");
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunSystemctl(
        IEnumerable<string> arguments,
        CancellationToken ct)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "systemctl",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        foreach (var argument in arguments)
            process.StartInfo.ArgumentList.Add(argument);

        process.Start();

        var outputTask = process.StandardOutput.ReadToEndAsync(ct);
        var errorTask = process.StandardError.ReadToEndAsync(ct);

        using var timeoutCts = new CancellationTokenSource(OperationTimeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            ct, timeoutCts.Token);

        try
        {
            await process.WaitForExitAsync(linkedCts.Token);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(true);
            }
            catch { }

            if (ct.IsCancellationRequested)
                throw;

            throw new TimeoutException();
        }

        return (
            process.ExitCode,
            await outputTask,
            await errorTask);
    }

    private static Dictionary<string, string> ParseProperties(string output)
    {
        var properties = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            int index = line.IndexOf('=');

            if (index <= 0)
                continue;

            properties[line[..index].Trim()] = line[(index + 1)..].Trim();
        }

        return properties;
    }

    private static ServiceDto CreateDto(Dictionary<string, string> properties)
    {
        int? pid = null;

        if (int.TryParse(properties.GetValueOrDefault("MainPID"), out int parsedPid)
            && parsedPid > 0)
        {
            pid = parsedPid;
        }

        return new ServiceDto
        {
            Name = properties.GetValueOrDefault("Id", ""),
            Description = properties.GetValueOrDefault("Description", ""),
            Status = properties.GetValueOrDefault("ActiveState", "unknown"),
            Pid = pid,
            Group = ""
        };
    }

    private static bool IsValidName(string name)
    {
        return !string.IsNullOrWhiteSpace(name)
            && name.Length <= 256
            && Regex.IsMatch(name, @"^[a-zA-Z0-9_.@:-]+$");
    }

    private static ServiceActionResult HandleException(Exception ex)
    {
        if (ex is Win32Exception)
            return new(ServiceActionError.AccessDenied, "Unable to execute systemctl.");

        return new(ServiceActionError.Failed, ex.Message);
    }
}
