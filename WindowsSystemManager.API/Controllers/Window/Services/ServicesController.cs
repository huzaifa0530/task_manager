using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.DTOs.Services;
using WindowsSystemManager.Application.Interfaces.Services;

namespace WindowsSystemManager.API.Controllers.Window.Services
{
    [Route("api/[controller]")]
    [ApiController]
    public class ServicesController : ControllerBase
    {
        private readonly IServiceInfoService _serviceInfoService;

        public ServicesController(IServiceInfoService serviceInfoService)
        {
            _serviceInfoService = serviceInfoService;
        }

        [HttpGet]
        public async Task<List<ServiceDto>> GetAll(CancellationToken ct)
            => await _serviceInfoService.GetAllServices(ct);

        // GET api/services/{name}
        [HttpGet("{name}")]
        public async Task<ActionResult<ServiceDto>> GetByName(string name, CancellationToken ct)
        {
            var service = await _serviceInfoService.GetServiceByName(name, ct);
            return service is null ? NotFound() : Ok(service);
        }
    }
}