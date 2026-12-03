using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using PhongApp.Core.Modules;
using PhongApp.Core.Settings;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport;

// 🔵 Intent: Daily report module. Still a stub view/tray (task 013); services are added task by task.
public sealed class DailyReportModule : IAppModule
{
    public string Id => "daily-report";

    public string Title => "Báo cáo hàng ngày";

    public int Order => 10;

    // 🔵 Intent: Typed settings accessor and the reminder-time bridge for the general tab (decision Q5).
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IDailyReportSettingsAccessor, DailyReportSettingsAccessor>();
        services.AddSingleton<IReportTimeSetting, ReportTimeSetting>();
    }

    public FrameworkElement CreateView(IServiceProvider services) =>
        new TextBlock { Text = "Báo cáo hàng ngày (đang phát triển)", Margin = new Thickness(16) };

    public Task OnStartedAsync(IServiceProvider services, CancellationToken ct) => Task.CompletedTask;

    public IReadOnlyList<ModuleCommand> GetTrayCommands(IServiceProvider services) => [];
}
