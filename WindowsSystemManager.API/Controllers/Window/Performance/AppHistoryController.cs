
using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.API.Controllers.Window.Performance;

[ApiController]
[Route("api/performance/app-history")]
public sealed class AppHistoryController : ControllerBase
{
    private readonly IAppHistoryService _service;

    public AppHistoryController(IAppHistoryService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
        => Ok(await _service.GetAppHistoryAsync(ct));
}