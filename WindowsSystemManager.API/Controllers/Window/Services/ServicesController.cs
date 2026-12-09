
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using System.Net;
using WindowsSystemManager.Application.DTOs.Services;
using WindowsSystemManager.Application.Interfaces.Services;

namespace WindowsSystemManager.API.Controllers.Window.Services;

[Route("api/[controller]")]
[ApiController]
public class ServicesController : ControllerBase
{
    private readonly IServiceControlService _serviceControlService;
    private readonly IServiceInfoService _serviceInfoService;

    public ServicesController(
        IServiceControlService serviceControlService,
        IServiceInfoService serviceInfoService)
    {
        _serviceControlService = serviceControlService;
        _serviceInfoService = serviceInfoService;
    }

    // GET api/Services
    // Fetch all Windows or Linux services.
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var services = await _serviceInfoService.GetAllServices(ct);

        return Ok(services);
    }

    // GET api/Services/{name}/info
    // Fetch information about a specific service.
    [HttpGet("{name}/info")]
    public async Task<IActionResult> GetByName(
        string name,
        CancellationToken ct)
    {
        var service = await _serviceInfoService.GetServiceByName(name, ct);

        return service is null
            ? NotFound(new { message = $"Service '{name}' was not found." })
            : Ok(service);
    }

    // GET api/Services/{name}/current
    [HttpGet("{name}/current")]
    public async Task<IActionResult> GetCurrent(
        string name,
        CancellationToken ct)
    {
        var result = await _serviceControlService.GetCurrent(name, ct);

        return ToActionResult(result);
    }

    // POST api/Services/{name}/actions/{action}
    [HttpPost("{name}/actions/{action}")]
    public async Task<IActionResult> Execute(
        string name,
        string action,
        CancellationToken ct)
    {
        if (!Enum.TryParse<ServiceAction>(action, true, out var serviceAction) ||
            !Enum.IsDefined(serviceAction))
        {
            return BadRequest(
                "Invalid service action. Use Start, Stop, or Restart.");
        }

        var result = await _serviceControlService.Execute(
            name,
            serviceAction,
            ct);

        return ToActionResult(result);
    }
    // POST api/Services/open-console
    [HttpPost("open-console")]
    public IActionResult OpenConsole([FromBody] OpenConsoleRequest request)
    {
        var remote = HttpContext.Connection.RemoteIpAddress;
        if (remote is null || !IPAddress.IsLoopback(remote))
            return StatusCode(403, new { message = "Only allowed from localhost." });

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "mmc.exe",
                Arguments = "services.msc",
                UseShellExecute = true,
            };

            System.Diagnostics.Process.Start(psi);

            return Ok(new
            {
                message = "Services console opened.",
                service = request?.ServiceName ?? null,
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                message = $"Failed to open Services console: {ex.Message}",
            });
        }
    }
    private IActionResult ToActionResult(ServiceActionResult result)
    {
        return result.Error switch
        {
            ServiceActionError.None => Ok(result),
            ServiceActionError.InvalidName => BadRequest(result),
            ServiceActionError.NotFound => NotFound(result),
            ServiceActionError.AccessDenied => StatusCode(403, result),
            ServiceActionError.Timeout => StatusCode(408, result),
            _ => StatusCode(500, result)
        };
    }
}
public record OpenConsoleRequest(string? ServiceName);