using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using WindowsSystemManager.Application.Interfaces.Services;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Services;

public sealed class LinuxServiceControlService : IServiceControlService
{
    private static readonly Regex ValidName =
        new(@"^[A-Za-z0-9_@\\][A-Za-z0-9_@:.\\\-]{0,200}\z", RegexOptions.Compiled);

    private readonly ILogger<LinuxServiceControlService> _logger;

    public LinuxServiceControlService(ILogger<LinuxServiceControlService> logger) => _logger = logger;

    public async Task<ServiceActionResult> GetCurrent(string name, CancellationToken ct = default)
    {
        if (!ValidName.IsMatch(name))
            return new(ServiceActionError.InvalidName, "Invalid service name.");

        var (exitCode, output, error) = await Run(ct, TimeSpan.FromSeconds(10),
            "show", Unit(name), "--no-pager",
            "--property=Id,Description,ActiveState,MainPID,Slice,LoadState");

        if (exitCode != 0)
            return Failure(exitCode, error);

        var service = LinuxServiceReader.Parse(output).FirstOrDefault();

        if (service is null || output.Contains("LoadState=not-found"))
            return new(ServiceActionError.NotFound, $"Service '{name}' was not found.");

        return new(ServiceActionError.None, "OK", service);
    }

    public async Task<ServiceActionResult> Execute(
        string name, ServiceAction action, CancellationToken ct = default)
    {
        var before = await GetCurrent(name, ct);
        if (before.Error != ServiceActionError.None)
            return before;

        string verb = action.ToString().ToLowerInvariant();
        _logger.LogInformation("Service action {Action} requested for {Service}.", verb, name);

        var (exitCode, _, error) = await Run(ct, TimeSpan.FromSeconds(60),
            verb, Unit(name), "--no-ask-password");

        if (exitCode != 0)
        {
            _logger.LogWarning("systemctl {Action} {Service} failed: {Error}", verb, name, error);
            return Failure(exitCode, error);
        }

        var after = await GetCurrent(name, ct);
        return after with { Message = $"{verb} completed." };
    }

    private static string Unit(string name) =>
        name.EndsWith(".service", StringComparison.Ordinal) ? name : name + ".service";

    private static ServiceActionResult Failure(int exitCode, string error)
    {
        if (exitCode == -1)
            return new(ServiceActionError.Timeout, "systemctl did not finish in time.");

        bool denied =
            error.Contains("Access denied", StringComparison.OrdinalIgnoreCase) ||
            error.Contains("authentication required", StringComparison.OrdinalIgnoreCase) ||
            error.Contains("Permission denied", StringComparison.OrdinalIgnoreCase);

        return new(denied ? ServiceActionError.AccessDenied : ServiceActionError.Failed, error.Trim());
    }

    // Exit code -1 means timeout
    private static async Task<(int ExitCode, string Output, string Error)> Run(
        CancellationToken ct, TimeSpan limit, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("systemctl")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (string argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start systemctl.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(limit);

        try
        {
            Task<string> output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            Task<string> error = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);

            return (process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill();
            ct.ThrowIfCancellationRequested();
            return (-1, "", "");
        }
    }
}