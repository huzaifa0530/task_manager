using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.Interfaces.Performance;
namespace WindowsSystemManager.API.Controllers.Performance;

[ApiController]
[Route("api/[controller]")]
public sealed class PerformanceHeaderController : ControllerBase
{
    private readonly IPerformanceHeaderService _service;

    public PerformanceHeaderController(IPerformanceHeaderService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetPerformanceHeader()
    {
        var result = await _service.GetPerformanceHeaderAsync();
        return Ok(result);
    }
}