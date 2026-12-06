
using System.ComponentModel;
using System.Diagnostics;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using WindowsSystemManager.Application.DTOs.Services;
using WindowsSystemManager.Application.Interfaces.Services;

namespace WindowsSystemManager.Infrastructure.Services.Window.WindowsServices;

public sealed class WindowsServiceControlService : IServiceControlService
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public Task<ServiceActionResult> GetCurrent(string name, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();

            if (!IsValidName(name))
                return new ServiceActionResult(ServiceActionError.InvalidName, "Invalid service name.");

            try
            {
                using var service = new ServiceController(name);
                var status = service.Status;

                return new ServiceActionResult(
                    ServiceActionError.None,
                    "Service found.",
                    CreateDto(service, status));
            }
            catch (InvalidOperationException ex)
            {
                return HandleException(ex);
            }
            catch (Win32Exception ex)
            {
                return HandleException(ex);
            }
        }, ct);
    }

    public Task<ServiceActionResult> Execute(
        string name,
        ServiceAction action,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();

            if (!IsValidName(name))
                return new ServiceActionResult(ServiceActionError.InvalidName, "Invalid service name.");

            try
            {
                using var service = new ServiceController(name);

                switch (action)
                {
                    case ServiceAction.Start:
                        if (service.Status != ServiceControllerStatus.Running)
                        {
                            service.Start();
                            service.WaitForStatus(ServiceControllerStatus.Running, Timeout);
                        }
                        break;

                    case ServiceAction.Stop:
                        if (service.Status != ServiceControllerStatus.Stopped)
                        {
                            service.Stop();
                            service.WaitForStatus(ServiceControllerStatus.Stopped, Timeout);
                        }
                        break;

                    case ServiceAction.Restart:
                        if (service.Status != ServiceControllerStatus.Stopped)
                        {
                            service.Stop();
                            service.WaitForStatus(ServiceControllerStatus.Stopped, Timeout);
                        }

                        service.Start();
                        service.WaitForStatus(ServiceControllerStatus.Running, Timeout);
                        break;

                    default:
                        return new ServiceActionResult(
                            ServiceActionError.Failed,
                            "Unsupported service action.");
                }

                service.Refresh();

                return new ServiceActionResult(
                    ServiceActionError.None,
                    $"Service {action.ToString().ToLowerInvariant()} completed successfully.",
                    CreateDto(service, service.Status));
            }
            catch (System.ServiceProcess.TimeoutException ex)
            {
                return new ServiceActionResult(ServiceActionError.Timeout, ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return HandleException(ex);
            }
            catch (Win32Exception ex)
            {
                return HandleException(ex);
            }
        }, ct);
    }

    private static ServiceDto CreateDto(
        ServiceController service,
        ServiceControllerStatus status)
    {
        return new ServiceDto
        {
            Name = service.ServiceName,
            Description = service.DisplayName,
            Status = status.ToString(),
            Pid = GetProcessId(service.ServiceName),
            Group = ""
        };
    }

    private static int? GetProcessId(string serviceName)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = $"queryex \"{serviceName}\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                }
            };

            process.Start();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(5000);

            var match = Regex.Match(output, @"PID\s*:\s*(\d+)",
                RegexOptions.IgnoreCase);

            if (match.Success && int.TryParse(match.Groups[1].Value, out int pid))
                return pid;

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static bool IsValidName(string name)
    {
        return !string.IsNullOrWhiteSpace(name)
            && name.Length <= 256
            && !name.Contains('"')
            && !name.Contains('\0');
    }

    private static ServiceActionResult HandleException(Exception ex)
    {
        var error = ex is Win32Exception win32
            ? win32.NativeErrorCode
            : (ex.InnerException as Win32Exception)?.NativeErrorCode ?? 0;

        return error switch
        {
            5 => new ServiceActionResult(
                ServiceActionError.AccessDenied, "Access denied. Run the application with administrator privileges."),

            1060 => new ServiceActionResult(
                ServiceActionError.NotFound, "Service was not found."),

            _ => new ServiceActionResult(
                ServiceActionError.Failed, ex.Message)
        };
    }
}
