
using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.DTOs.Processes;
using WindowsSystemManager.Application.Interfaces.Processes;

namespace WindowsSystemManager.API.Controllers.Window;

[Route("api/[controller]")]
[ApiController]
public class ProcessesController : ControllerBase
{
    private readonly IProcessService _processService;
    private readonly IProcessGroupingService _groupingService;

    public ProcessesController(
        IProcessService processService,
        IProcessGroupingService groupingService)
    {
        _processService = processService;
        _groupingService = groupingService;
    }

    [HttpGet]
    public async Task<ActionResult<List<ProcessDto>>> GetProcesses()
    {
        var processes = await _processService.GetAllProcesses();
        return Ok(processes);
    }

    [HttpGet("grouped")]
    public async Task<ActionResult<List<GroupedProcessDto>>> GetGroupedProcesses()
    {
        var processes = await _processService.GetAllProcesses();
        var groupedProcesses = _groupingService.GroupProcesses(processes);

        return Ok(groupedProcesses);
    }

    [HttpGet("{pid:int}")]
    public ActionResult<ProcessDto> GetProcessById(int pid)
    {
        if (pid <= 0)
            return BadRequest("Invalid process ID.");

        try
        {
            var process = _processService.GetProcessById(pid);
            return Ok(process);
        }
        catch (InvalidOperationException)
        {
            return NotFound($"Process {pid} was not found.");
        }
        catch (ArgumentException)
        {
            return NotFound($"Process {pid} was not found.");
        }
    }
}
