using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.Interfaces.Perfomance;
namespace WindowsSystemManager.API.Controllers.Performance;

[ApiController]
[Route("api/[controller]")]
public sealed class UsersPerformanceController : ControllerBase
{
    private readonly IUserPerformanceService _service;
    public UsersPerformanceController(IUserPerformanceService service)
    {
        _service = service;
    }
    [HttpGet]
    public async Task<IActionResult> GetUsersPerformance()
    {
        var result = await _service.GetUsersPerformanceAsync();
        return Ok(result);
    }
}