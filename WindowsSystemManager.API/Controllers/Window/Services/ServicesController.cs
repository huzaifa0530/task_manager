
using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.DTOs.Services;
using WindowsSystemManager.Application.Interfaces.Services;

namespace WindowsSystemManager.API.Controllers.Window.Services;

[Route("api/[controller]")]
[ApiController]
public class ServicesController : ControllerBase
{
    private readonly IServiceControlService _serviceControlService;

    public ServicesController(IServiceControlService serviceControlService)
    {
        _serviceControlService = serviceControlService;
    }



    [HttpGet("{name}/current")]
    public async Task<IActionResult> GetCurrent(
        string name,
        CancellationToken ct)
    {
        var result = await _serviceControlService.GetCurrent(name, ct);

        return ToActionResult(result);
    }

    [HttpPost("{name}/actions/{action}")]
    public async Task<IActionResult> Execute(
        string name,
        string action,
        CancellationToken ct)
    {
        if (!Enum.TryParse<ServiceAction>(action, true, out var serviceAction) ||
            !Enum.IsDefined(serviceAction))
        {
            return BadRequest("Invalid service action. Use Start, Stop, or Restart.");
        }

        var result = await _serviceControlService.Execute(
            name,
            serviceAction,
            ct);

        return ToActionResult(result);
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
