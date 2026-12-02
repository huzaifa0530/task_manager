
using Microsoft.Extensions.DependencyInjection;
using WindowsSystemManager.Application.Interfaces.Perfomance;
using WindowsSystemManager.Application.Interfaces.Processes;
using WindowsSystemManager.Application.Interfaces.Services;
using WindowsSystemManager.Application.Interfaces.Startup;
using WindowsSystemManager.Application.Interfaces.User;
using WindowsSystemManager.Infrastructure.Services.Linux.Processes;
using WindowsSystemManager.Infrastructure.Services.Performance;
using WindowsSystemManager.Infrastructure.Services.Performance.AppHistory;
using WindowsSystemManager.Infrastructure.Services.Performance.Cpu;
using WindowsSystemManager.Infrastructure.Services.Performance.Disk;
using WindowsSystemManager.Infrastructure.Services.Performance.Gpu;
using WindowsSystemManager.Infrastructure.Services.Performance.Memory;
using WindowsSystemManager.Infrastructure.Services.Performance.Netwrok;
using WindowsSystemManager.Infrastructure.Services.Processes;
using WindowsSystemManager.Infrastructure.Services.Processes.Cpu;
using WindowsSystemManager.Infrastructure.Services.Processes.Detail;
using WindowsSystemManager.Infrastructure.Services.Processes.Disk;
using WindowsSystemManager.Infrastructure.Services.Processes.Gpu;
using WindowsSystemManager.Infrastructure.Services.Processes.Memory;
using WindowsSystemManager.Infrastructure.Services.Processes.Network;
using WindowsSystemManager.Infrastructure.Services.Processes.Power;
using WindowsSystemManager.Infrastructure.Services.Processes.User;
using WindowsSystemManager.Infrastructure.Services.Startup;
using WindowsSystemManager.Infrastructure.Services.WindowsServices;

namespace WindowsSystemManager.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services)
        {
            if (OperatingSystem.IsLinux())
            {
                // Linux services
                services.AddScoped<IProcessService, LinuxProcessService>();

                return services;
            }

            if (OperatingSystem.IsWindows())
            {
                // Windows services
                services.AddScoped<IProcessService, ProcessService>();

                services.AddSingleton<PowerUsageMonitor>();
                services.AddTransient<ProcessCpuMonitor>();
                services.AddSingleton<ProcessCpuUsageCache>();
                services.AddSingleton<ProcessMemoryMonitor>();
                services.AddSingleton<ProcessDiskUsageCache>();

                services.AddSingleton<ProcessDiskEtwMonitor>();
                services.AddSingleton<ProcessNetworkEtwMonitor>();
                services.AddSingleton<ProcessNetworkUsageCache>();
                services.AddSingleton<ProcessNetworkRateCalculator>();

                services.AddSingleton<ProcessNetworkMonitor>();
                services.AddHostedService(provider =>
                    provider.GetRequiredService<ProcessNetworkMonitor>());

                services.AddHostedService<ProcessDiskBackgroundMonitor>();
                services.AddHostedService<ProcessCpuBackgroundMonitor>();

                services.AddSingleton<GpuUsageCache>();
                services.AddHostedService<GpuBackgroundMonitor>();
                services.AddSingleton<ProcessUserMonitor>();

                services.AddSingleton<SystemCpuMonitor>();
                services.AddSingleton<CpuHistoryCache>();
                services.AddHostedService<SystemPerformanceCollector>();

                services.AddScoped<
                    ISystemCpuPerformanceService,
                    SystemCpuPerformanceService>();

                services.AddSingleton<CpuHardwareInfoService>();
                services.AddSingleton<CpuSystemStatisticsService>();

                services.AddSingleton<GpuHistoryCache>();
                services.AddSingleton<Services.Performance.Gpu.GpuMonitor>();
                services.AddHostedService(provider =>
                    provider.GetRequiredService<Services.Performance.Gpu.GpuMonitor>());

                services.AddSingleton<GpuHardwareInfoService>();
                services.AddScoped<IGpuPerformanceService, GpuPerformanceService>();

                services.AddSingleton<WifiMonitor>();
                services.AddHostedService(provider =>
                    provider.GetRequiredService<WifiMonitor>());

                services.AddScoped<INetworkPerformanceService, NetworkPerformanceService>();

                services.AddSingleton<DiskMetricCache>();
                services.AddSingleton<DiskHardwareInfoService>();
                services.AddHostedService<DiskMonitor>();
                services.AddScoped<IDiskPerformanceService, DiskPerformanceService>();

                services.AddSingleton<MemoryMetricCache>();
                services.AddHostedService<MemoryMonitor>();
                services.AddSingleton<MemoryHardwareInfoService>();
                services.AddScoped<IMemoryPerformanceService, MemoryPerformanceService>();

                services.AddSingleton<SrumReader>();
                services.AddSingleton<AppHistoryCache>();
                services.AddHostedService<AppHistoryBackgroundMonitor>();
                services.AddScoped<IAppHistoryService, AppHistoryService>();

                services.AddSingleton<WindowsServiceReader>();
                services.AddSingleton<ServicesCache>();
                services.AddHostedService<ServicesBackgroundMonitor>();
                services.AddScoped<IServiceInfoService, ServiceInfoService>();

                services.AddScoped<IUserPerformanceService, UserPerformanceService>();
                services.AddScoped<IPerformanceHeaderService, PerformanceHeaderService>();

                services.AddSingleton<StartupReader>();
                services.AddSingleton<IStartupService, StartupService>();

                services.AddSingleton<ProcessDetailsReader>();
                services.AddSingleton<ProcessDetailsCache>();
                services.AddHostedService<ProcessDetailsBackgroundMonitor>();
                services.AddScoped<IProcessDetailsService, ProcessDetailsService>();

                return services;
            }

            throw new PlatformNotSupportedException(
                "Only Windows and Linux are supported.");
        }
    }
}
