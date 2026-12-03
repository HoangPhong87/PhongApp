using Microsoft.Extensions.DependencyInjection;
using PhongApp.Core.Platform;
using PhongApp.Core.Settings;
using PhongApp.Core.Time;
using PhongApp.Core.Ui;
using PhongApp.Services;

namespace PhongApp.Hosting;

/// <summary>Core service registrations of the host (modules add their own via ModuleLoader).</summary>
public static class ServiceRegistration
{
    public const string AutoStartValueName = "PhongApp";

    // 🔵 Intent: Task 007 step 4 — every platform/core port bound to its production implementation, all singletons.
    public static IServiceCollection AddPhongAppCore(this IServiceCollection services, IAppPaths paths)
    {
        services.AddSingleton(paths);
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<ISettingsStore, JsonSettingsStore>();
        services.AddSingleton<IStateStore, JsonStateStore>();
        services.AddSingleton<IWorkdayCalendar, WorkdayCalendar>();
        services.AddSingleton<ISecretProtector, DpapiProtector>();
        services.AddSingleton<IAutoStartService>(
            _ => new RegistryAutoStartService(AutoStartValueName, Environment.ProcessPath ?? string.Empty));
        services.AddSingleton<IPowerEvents, SystemPowerEvents>();
        services.AddSingleton<IUserNotifier, WpfUserNotifier>();
        services.AddSingleton<IClipboard, WpfClipboard>();
        services.AddSingleton<IFileDialogService, WpfFileDialogService>();
        services.AddTransient<GeneralSettingsViewModel>();
        return services;
    }
}
