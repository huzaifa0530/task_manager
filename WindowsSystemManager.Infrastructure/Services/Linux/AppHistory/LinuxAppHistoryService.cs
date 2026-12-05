using System.Globalization;
using WindowsSystemManager.Application.DTOs.Peromomance.AppHistory;
using WindowsSystemManager.Application.Interfaces.Perfomance;

namespace WindowsSystemManager.Infrastructure.Services.Linux.AppHistory;

public sealed class LinuxAppHistoryService : IAppHistoryService
{
    private readonly LinuxAppHistoryTracker _tracker;

    public LinuxAppHistoryService(LinuxAppHistoryTracker tracker) => _tracker = tracker;

    public Task<IReadOnlyList<AppHistoryDto>> GetAppHistoryAsync(CancellationToken ct = default)
    {
        IReadOnlyList<AppHistoryDto> items = _tracker.GetTotals()
            .OrderByDescending(p => p.Value)
            .Select(p =>
            {
                var time = TimeSpan.FromSeconds(p.Value);

                return new AppHistoryDto
                {
                    Name = p.Key,
                    CpuTime = string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}",
                        (int)time.TotalHours, time.Minutes, time.Seconds),
                    CpuTimeSeconds = Math.Round(p.Value, 2)
                };
            })
            .ToList();

        return Task.FromResult(items);
    }
}