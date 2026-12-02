
using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.API.Controllers.Window.Performance;

[ApiController]
[Route("api/performance/cpu")]
public sealed class CpuPerformanceController : ControllerBase
{
    private readonly ISystemCpuPerformanceService _cpuPerformanceService;

    public CpuPerformanceController(
        ISystemCpuPerformanceService cpuPerformanceService)
    {
        _cpuPerformanceService = cpuPerformanceService;
    }

    [HttpGet]
    public async Task<ActionResult<CpuPerformanceDto>> GetCpuPerformance()
    {
        var result =
            await _cpuPerformanceService.GetCpuPerformanceAsync();

        return Ok(result);
    }
}
