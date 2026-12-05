
using Microsoft.Extensions.DependencyInjection;
using WindowsSystemManager.Application.Interfaces.Perfomance;
using WindowsSystemManager.Application.Interfaces.Processes;
using WindowsSystemManager.Application.Interfaces.Services;
using WindowsSystemManager.Application.Interfaces.Startup;
using WindowsSystemManager.Application.Interfaces.User;
using WindowsSystemManager.Infrastructure.Services.Linux.AppHistory;
using WindowsSystemManager.Infrastructure.Services.Linux.Details;
using WindowsSystemManager.Infrastructure.Services.Linux.Processes;
using WindowsSystemManager.Infrastructure.Services.Linux.Services;
using WindowsSystemManager.Infrastructure.Services.Linux.Startup;
using WindowsSystemManager.Infrastructure.Services.Window.Performance;
using WindowsSystemManager.Infrastructure.Services.Window.Performance.AppHistory;
using WindowsSystemManager.Infrastructure.Services.Window.Performance.Cpu;
using WindowsSystemManager.Infrastructure.Services.Window.Performance.Disk;
using WindowsSystemManager.Infrastructure.Services.Window.Performance.Gpu;
using WindowsSystemManager.Infrastructure.Services.Window.Performance.Memory;
using WindowsSystemManager.Infrastructure.Services.Window.Performance.Netwrok;
using WindowsSystemManager.Infrastructure.Services.Window.Processes;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Cpu;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Detail;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Detail;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Disk;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Gpu;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Memory;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Network;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.Power;
using WindowsSystemManager.Infrastructure.Services.Window.Processes.User;
using WindowsSystemManager.Infrastructure.Services.Window.Startup;
using WindowsSystemManager.Infrastructure.Services.Window.WindowsServices;
using WindowsSystemManager.Infrastructure.Services.Window.WindowsServices;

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
                services.AddSingleton<LinuxProcessDiskMonitor>();



                // Details tab
                services.AddSingleton<LinuxProcessDetailsReader>();
                services.AddSingleton<ProcessDetailsCache>();
                services.AddHostedService<LinuxProcessDetailsBackgroundMonitor>();
                services.AddScoped<IProcessDetailsService, ProcessDetailsService>();

                // Services tab
                services.AddSingleton<LinuxServiceReader>();
                services.AddSingleton<ServicesCache>();
                services.AddHostedService<LinuxServicesBackgroundMonitor>();
                services.AddScoped<IServiceInfoService, ServiceInfoService>();

                // Startup tab
                services.AddSingleton<IStartupService, LinuxStartupService>();

                // App history tab
                services.AddSingleton<LinuxAppHistoryTracker>();
                services.AddHostedService(provider =>
                    provider.GetRequiredService<LinuxAppHistoryTracker>());
                services.AddScoped<IAppHistoryService, LinuxAppHistoryService>();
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
                services.AddSingleton<Services.Window.Performance.Gpu.GpuMonitor>();
                services.AddHostedService(provider =>
                    provider.GetRequiredService<Services.Window.Performance.Gpu.GpuMonitor>());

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
