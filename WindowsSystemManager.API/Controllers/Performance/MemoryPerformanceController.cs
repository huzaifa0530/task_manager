using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.Interfaces.Performance;
namespace WindowsSystemManager.API.Controllers.Performance;

[ApiController]
[Route("api/[controller]")]
public sealed class MemoryPerformanceController : ControllerBase
{
    private readonly IMemoryPerformanceService _service;
    public MemoryPerformanceController(IMemoryPerformanceService service) => _service = service;
    [HttpGet]
    public IActionResult GetMemoryPerformance() => Ok(_service.GetMemoryPerformance());
}