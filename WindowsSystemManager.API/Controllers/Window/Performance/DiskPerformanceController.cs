
using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.API.Controllers.Window.Performance;

[ApiController]
[Route("api/[controller]")]
public sealed class DiskPerformanceController : ControllerBase
{
    private readonly IDiskPerformanceService _service;

    public DiskPerformanceController(IDiskPerformanceService service)
    {
        _service = service;
    }

    [HttpGet]
    public IActionResult GetDiskPerformance()
    {
        return Ok(_service.GetDiskPerformance());
    }
}
