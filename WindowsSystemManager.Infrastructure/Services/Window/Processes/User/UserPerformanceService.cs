using WindowsSystemManager.Application.DTOs.User;
using WindowsSystemManager.Application.Interfaces.Processes;
using WindowsSystemManager.Application.Interfaces.User;
using WindowsSystemManager.Application.Interfaces.User;
namespace WindowsSystemManager.Infrastructure.Services.Window.Processes.User;

public sealed class UserPerformanceService : IUserPerformanceService
{
    private readonly IProcessService _processService;
    public UserPerformanceService(IProcessService processService)
    {
        _processService = processService;
    }
    public async Task<List<UserPerformanceDto>> GetUsersPerformanceAsync()
    {
        var processes = await _processService.GetAllProcesses();
        var users = processes
            .GroupBy(p => new
            {
                Username = string.IsNullOrWhiteSpace(p.username)
                    ? "UNKNOWN"
                    : p.username.Trim().ToUpperInvariant(),
                p.SessionId
            })
            .Select(group =>
            {
                var items = group.ToList();
                double upload = items.Sum(p => p.NetworkUploadBytesPerSecond);
                double download = items.Sum(p => p.NetworkDownloadBytesPerSecond);
                double read = items.Sum(p => p.DiskReadMBps);
                double write = items.Sum(p => p.DiskWriteMBps);
                var engines = items
                    .Select(p => p.GPU_engine)
                    .Where(e => !string.IsNullOrWhiteSpace(e) && e != "N/A")
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                return new UserPerformanceDto
                {
                    Username = items.First().username,
                    SessionId = group.Key.SessionId,
                    SessionStatus = items.Any(p => p.SessionStatus == "Active")
                        ? "Active"
                        : items.Any(p => p.SessionStatus == "Disconnected")
                            ? "Disconnected"
                            : "Unknown",
                    ProcessCount = items.Count,
                    CPU = items.Sum(p => p.CPU),
                    MemoryUsageBytes = items.Sum(p => p.MemoryUsage),
                    MemoryUsageMB = items.Sum(p => p.MemoryUsage) / (1024.0 * 1024.0),
                    DiskReadMBps = read,
                    DiskWriteMBps = write,
                    DiskTotalMBps = read + write,
                    NetworkUploadBytesPerSecond = upload,
                    NetworkDownloadBytesPerSecond = download,
                    NetworkMbps = (upload + download) * 8 / 1_000_000,
                    GPUUsagePercentage = items.Sum(p => p.GPUUsagePercentage),
                    GPUEngines = engines,
                    Processes = items.Select(p => p.ProcessName).Distinct().ToList()
                };
            })
            .OrderByDescending(u => u.CPU)
            .ToList();
        return users;
    }
}