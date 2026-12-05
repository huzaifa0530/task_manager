using System.Net;
using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.Interfaces.Processes;
using WindowsSystemManager.Application.Interfaces.Services;

namespace WindowsSystemManager.API.Controllers.Window.Services
{
    [Route("api/services/{name}")]
    [ApiController]
    public class ServiceActionsController : ControllerBase
    {
        private readonly IServiceControlService _control;
        private readonly IProcessDetailsService _details;

        public ServiceActionsController(IServiceControlService control, IProcessDetailsService details)
        {
            _control = control;
            _details = details;
        }

        // POST api/services/{name}/start
        [HttpPost("start")]
        public Task<IActionResult> Start(string name) => Run(name, ServiceAction.Start);

        // POST api/services/{name}/stop
        [HttpPost("stop")]
        public Task<IActionResult> Stop(string name) => Run(name, ServiceAction.Stop);

        // POST api/services/{name}/restart
        [HttpPost("restart")]
        public Task<IActionResult> Restart(string name) => Run(name, ServiceAction.Restart);

        // GET api/services/{name}/details   ("Go to details")
        [HttpGet("details")]
        public async Task<IActionResult> GoToDetails(string name, CancellationToken ct)
        {
            var result = await _control.GetCurrent(name, ct);
            if (result.Error != ServiceActionError.None) return ToError(result);

            if (result.Service!.Pid is not int pid)
                return Conflict(new { message = "The service has no running process." });

            var process = await _details.GetDetailsByPid(pid, ct);
            return process is null
                ? NotFound(new { message = $"Process {pid} is not in the list yet. Try again." })
                : Ok(process);
        }

        // GET api/services/{name}/search-online   (the frontend opens the url)
        [HttpGet("search-online")]
        public IActionResult SearchOnline(string name)
        {
            var query = Uri.EscapeDataString($"{name} linux service");
            return Ok(new { url = $"https://www.bing.com/search?q={query}" });
        }

        private async Task<IActionResult> Run(string name, ServiceAction action)
        {
            var remote = HttpContext.Connection.RemoteIpAddress;
            if (remote is null || !IPAddress.IsLoopback(remote))
                return StatusCode(403, new { message = "Service control is only allowed locally." });

            var result = await _control.Execute(name, action, CancellationToken.None);

            return result.Error == ServiceActionError.None
                ? Ok(new { message = result.Message, service = result.Service })
                : ToError(result);
        }

        private IActionResult ToError(ServiceActionResult result)
        {
            int status = result.Error switch
            {
                ServiceActionError.InvalidName => 400,
                ServiceActionError.AccessDenied => 403,
                ServiceActionError.NotFound => 404,
                ServiceActionError.Timeout => 504,
                _ => 500
            };
            return StatusCode(status, new { message = result.Message });
        }
    }
}