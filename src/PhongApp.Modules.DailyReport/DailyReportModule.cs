using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using PhongApp.Core.Modules;
using PhongApp.Core.Settings;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport;

// 🔵 Intent: Stub so the host (task 007) can be wired; the real services, view and tray command come in task 013.
public sealed class DailyReportModule : IAppModule
{
    public string Id => "daily-report";

    public string Title => "Báo cáo hàng ngày";

    public int Order => 10;

    // 🟡 Intent: Interim IReportTimeSetting so the host's "Cài đặt" tab resolves (task 008); replaced in task 009.
    public void ConfigureServices(IServiceCollection services) =>
        services.AddSingleton<IReportTimeSetting, InterimReportTimeSetting>();

    public FrameworkElement CreateView(IServiceProvider services) =>
        new TextBlock { Text = "Báo cáo hàng ngày (đang phát triển)", Margin = new Thickness(16) };

    public Task OnStartedAsync(IServiceProvider services, CancellationToken ct) => Task.CompletedTask;

    public IReadOnlyList<ModuleCommand> GetTrayCommands(IServiceProvider services) => [];
}
