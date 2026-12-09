
using WindowsSystemManager.Application.DTOs.User;
using WindowsSystemManager.Application.Interfaces.Processes;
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
         .Where(p =>
             p.SessionId.HasValue &&
             p.SessionStatus == "Active")
         .GroupBy(p => p.SessionId!.Value)
                 .Select(group =>
            {
                var items = group.ToList();

                double upload = SumAvailable(
                    items.Select(p => p.NetworkUploadBytesPerSecond));

                double download = SumAvailable(
                    items.Select(p => p.NetworkDownloadBytesPerSecond));

                double read = SumAvailable(
                    items.Select(p => p.DiskReadMBps));

                double write = SumAvailable(
                    items.Select(p => p.DiskWriteMBps));

                var engines = items
                    .Select(p => p.GPU_engine)
                    .Where(e => !string.IsNullOrWhiteSpace(e) && e != "N/A")
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return new UserPerformanceDto
                {
                    Username = items
    .GroupBy(p => p.username)
    .OrderByDescending(g => g.Count())
    .First()
    .Key,

                    SessionId = group.Key,

                    SessionStatus = items.Any(p => p.SessionStatus == "Active")
                        ? "Active"
                        : items.Any(p => p.SessionStatus == "Disconnected")
                            ? "Disconnected"
                            : items.Any(p => p.SessionStatus == "Online")
                                ? "Online"
                                : "Unknown",

                    ProcessCount = items.Count,

                    CPU = SumAvailable(items.Select(p => p.CPU)),

                    MemoryUsageBytes = items
                        .Where(p => p.MemoryUsage >= 0)
                        .Sum(p => p.MemoryUsage),

                    MemoryUsageMB = items
                        .Where(p => p.MemoryUsage >= 0)
                        .Sum(p => p.MemoryUsage) / (1024.0 * 1024.0),

                    DiskReadMBps = read,
                    DiskWriteMBps = write,
                    DiskTotalMBps = read < 0 || write < 0
                        ? -1
                        : read + write,

                    NetworkUploadBytesPerSecond = upload,
                    NetworkDownloadBytesPerSecond = download,

                    NetworkMbps = upload < 0 || download < 0
                        ? -1
                        : (upload + download) * 8 / 1_000_000,

                    GPUUsagePercentage = SumAvailable(
                        items.Select(p => p.GPUUsagePercentage)),

                    GPUEngines = engines,

                    Processes = items
    .ToList()
                };
            })
            .OrderByDescending(u => u.CPU)
            .ToList();

        return users;
    }

    private static double SumAvailable(IEnumerable<double> values)
    {
        var available = values
            .Where(value => value >= 0 && double.IsFinite(value))
            .ToList();

        return available.Count == 0
            ? -1
            : available.Sum();
    }

    private sealed class UserSessionComparer :
        IEqualityComparer<(string Username, uint? SessionId)>
    {
        public bool Equals(
            (string Username, uint? SessionId) x,
            (string Username, uint? SessionId) y)
        {
            return x.SessionId == y.SessionId &&
                   string.Equals(
                       x.Username,
                       y.Username,
                       StringComparison.OrdinalIgnoreCase);
        }

        public int GetHashCode(
            (string Username, uint? SessionId) obj)
        {
            return HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Username),
                obj.SessionId);
        }
    }
}
