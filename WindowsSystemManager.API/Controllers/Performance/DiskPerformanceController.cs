
using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.Interfaces.Performance;

namespace WindowsSystemManager.API.Controllers.Performance;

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
