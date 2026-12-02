using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.API.Controllers.Window.Performance;

[ApiController]
[Route("api/[controller]")]
public sealed class GpuPerformanceController : ControllerBase
{
    private readonly IGpuPerformanceService _gpuPerformanceService;

    public GpuPerformanceController(IGpuPerformanceService gpuPerformanceService)
    {
        _gpuPerformanceService = gpuPerformanceService;
    }

    [HttpGet]
    public async Task<IActionResult> GetGpuPerformance()
    {
        var result = await _gpuPerformanceService.GetGpuPerformanceAsync();
        return Ok(result);
    }
}