using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.DTOs.Peromomance;
using WindowsSystemManager.Application.Interfaces.Perfomance;
namespace WindowsSystemManager.API.Controllers.Window.Performance;

[ApiController]
[Route("api/[controller]")]
public sealed class NetworkPerformanceController : ControllerBase
{
    private readonly INetworkPerformanceService _networkPerformanceService;
    public NetworkPerformanceController(INetworkPerformanceService networkPerformanceService)
    {
        _networkPerformanceService = networkPerformanceService;
    }
    [HttpGet("wifi")]
    public ActionResult<WifiPerformanceDto> GetWifiPerformance()
    {
        return Ok(_networkPerformanceService.GetWifiPerformance());
    }
}