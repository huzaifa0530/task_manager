using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;
using WindowsSystemManager.Application.DTOs.Processes;
using WindowsSystemManager.Application.Interfaces.Processes;
using WindowsSystemManager.Infrastructure.Services.Common;

namespace WindowsSystemManager.API.Controllers.Window;

public sealed record SetPriorityRequest(ProcessPriorityLevel Priority);
public sealed record SetAffinityRequest(List<int> Cores);

[ApiController]
[Route("api/processes/{pid:int}")]
public sealed class ProcessActionsController : ControllerBase
{
    private readonly IProcessActionService _actions;

    public ProcessActionsController(IProcessActionService actions) => _actions = actions;

    [HttpPost("end")]
    public IActionResult End(int pid) => Run(() => _actions.EndTask(pid), pid);

    [HttpPost("end-tree")]
    public IActionResult EndTree(int pid) => Run(() => _actions.EndProcessTree(pid), pid);

    [HttpPost("priority")]
    public IActionResult SetPriority(int pid, [FromBody] SetPriorityRequest body) =>
        Run(() => _actions.SetPriority(pid, body.Priority), pid);

    [HttpPost("affinity")]
    public IActionResult SetAffinity(int pid, [FromBody] SetAffinityRequest body) =>
        Run(() => _actions.SetAffinity(pid, body.Cores), pid);

    [HttpPost("open-location")]
    public IActionResult OpenLocation(int pid) => Run(() => _actions.OpenFileLocation(pid), pid);

    private IActionResult Run(Action action, int pid)
    {
        try
        {
            action();
            return NoContent();
        }
        catch (ArgumentException) when (!ModelState.IsValid || true)
        {
            return NotFound($"Process {pid} was not found.");
        }
        catch (Win32Exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, "Access denied. Run the API with higher privileges.");
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(StatusCodes.Status403Forbidden, "Access denied.");
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }


    }
    [HttpGet("properties")]
    public ActionResult<ProcessFilePropertiesDto> Properties(int pid)
    {
        try { return Ok(_actions.GetFileProperties(pid)); }
        catch (ArgumentException) { return NotFound($"Process {pid} was not found."); }
        catch (InvalidOperationException ex) { return Conflict(ex.Message); }
    }
}