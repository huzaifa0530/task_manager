using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.DTOs.Performance.Network;
using WindowsSystemManager.Application.Interfaces.Performance;
namespace WindowsSystemManager.API.Controllers.Performance;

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