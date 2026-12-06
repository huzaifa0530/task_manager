using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.Interfaces.Startup;

namespace WindowsSystemManager.API.Controllers.Window.Startup;

public sealed record StartupStateRequest(string Id, string StartupType, string Location, bool Enabled);

[ApiController]
[Route("api/startup")]
public sealed class StartupActionsController : ControllerBase
{
    private readonly IStartupService _startup;

    public StartupActionsController(IStartupService startup) => _startup = startup;

    [HttpPost("state")]
    public async Task<IActionResult> SetState([FromBody] StartupStateRequest body, CancellationToken ct)
    {
        try
        {
            await _startup.SetStartupEnabledAsync(
                body.Id, body.StartupType, body.Location, body.Enabled, ct);

            return NoContent();
        }
        catch (ArgumentException) { return NotFound("Startup item not found."); }
        catch (NotSupportedException ex) { return BadRequest(ex.Message); }
        catch (UnauthorizedAccessException) { return StatusCode(StatusCodes.Status403Forbidden, "Access denied."); }
    }
}