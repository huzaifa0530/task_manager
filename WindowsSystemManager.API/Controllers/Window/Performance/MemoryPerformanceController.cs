using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.Interfaces.Perfomance;
namespace WindowsSystemManager.API.Controllers.Window.Performance;

[ApiController]
[Route("api/[controller]")]
public sealed class MemoryPerformanceController : ControllerBase
{
    private readonly IMemoryPerformanceService _service;
    public MemoryPerformanceController(IMemoryPerformanceService service) => _service = service;
    [HttpGet]
    public IActionResult GetMemoryPerformance() => Ok(_service.GetMemoryPerformance());
}