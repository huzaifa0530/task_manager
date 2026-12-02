// Project: WindowsSystemManager.API
// Path:    Controllers/StartupController.cs  (new file)
using Microsoft.AspNetCore.Mvc;
using WindowsSystemManager.Application.DTOs.Startup;
using WindowsSystemManager.Application.Interfaces.Startup;

namespace WindowsSystemManager.API.Controllers.Window.Startup
{
    [Route("api/[controller]")]
    [ApiController]
    public class StartupController : ControllerBase
    {
        private readonly IStartupService _startupService;

        public StartupController(IStartupService startupService)
        {
            _startupService = startupService;
        }

        // GET api/startup
        [HttpGet]
        public async Task<List<StartupItemDto>> GetAll(CancellationToken ct)
            => await _startupService.GetStartupItems(ct);

        // TEMPORARY: shows the start of the raw Windows startup-measurement file, so the
        // High/Medium/Low logic can be built from its real format. Delete this method afterwards.
        // Run the API as Administrator.
        [HttpGet("debug-xml")]
        public IActionResult DebugXml()
        {
            const string folder = @"C:\Windows\System32\WDI\LogFiles\StartupInfo";

            try
            {
                if (!Directory.Exists(folder))
                    return Content($"Folder not found: {folder}", "text/plain");

                var sid = System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value ?? "";

                var files = Directory.GetFiles(folder, "*.xml")
                    .OrderByDescending(f => System.IO.File.GetLastWriteTimeUtc(f))
                    .ToList();

                var mine = files
                    .Where(f => Path.GetFileName(f).StartsWith(sid, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var pick = (mine.Count > 0 ? mine : files).FirstOrDefault();
                if (pick is null)
                    return Content($"No .xml files in {folder}", "text/plain");

                string text;
                using (var fs = new FileStream(pick, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(fs))
                    text = reader.ReadToEnd();

                var header =
                    $"Current user SID: {sid}\n" +
                    $"Files found: {string.Join(", ", files.Select(Path.GetFileName))}\n" +
                    $"File shown: {Path.GetFileName(pick)} (total {text.Length} characters)\n" +
                    "----- first 6000 characters -----\n";

                return Content(header + (text.Length > 6000 ? text[..6000] : text), "text/plain");
            }
            catch (UnauthorizedAccessException)
            {
                return Content("Access denied. Start the API as Administrator and try again.", "text/plain");
            }
        }
    }
}