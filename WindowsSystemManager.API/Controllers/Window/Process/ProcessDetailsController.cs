
using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.DTOs.Detail;
using WindowsSystemManager.Application.Interfaces.Processes;

namespace WindowsSystemManager.API.Controllers.Window.Process
{
    [Route("api/process-details")]
    [ApiController]
    public class ProcessDetailsController : ControllerBase
    {
        private readonly IProcessDetailsService _detailsService;

        public ProcessDetailsController(IProcessDetailsService detailsService)
        {
            _detailsService = detailsService;
        }

        [HttpGet]
        public async Task<List<ProcessDetailDto>> GetAll(CancellationToken ct)
            => await _detailsService.GetAllDetails(ct);

        [HttpGet("{pid:int}")]
        public async Task<ActionResult<ProcessDetailDto>> GetByPid(int pid, CancellationToken ct)
        {
            var item = await _detailsService.GetDetailsByPid(pid, ct);
            return item is null ? NotFound() : Ok(item);
        }
    }
}