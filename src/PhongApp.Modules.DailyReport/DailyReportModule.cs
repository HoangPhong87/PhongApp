using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using PhongApp.Core.Modules;
using PhongApp.Modules.DailyReport.Scheduling;
using PhongApp.Modules.DailyReport.Views;

namespace PhongApp.Modules.DailyReport;

// 🔵 Intent: Daily report module: popup from the scheduler and the tray (task 013). The tab view is task 014.
public sealed class DailyReportModule : IAppModule
{
    public string Id => "daily-report";

    public string Title => "Báo cáo hàng ngày";

    public int Order => 10;

    public void ConfigureServices(IServiceCollection services) => services.AddDailyReport();

    public FrameworkElement CreateView(IServiceProvider services) =>
        new TextBlock { Text = "Báo cáo hàng ngày (đang phát triển)", Margin = new Thickness(16) };

    // 🔵 Intent: Reminder → popup, then start the scheduler. 🟡 On host stop (ct) the handler is removed and the
    //    scheduler shut down so no popup appears while the app exits.
    public Task OnStartedAsync(IServiceProvider services, CancellationToken ct)
    {
        var scheduler = services.GetRequiredService<IReportScheduler>();
        var launcher = services.GetRequiredService<IReportPopupLauncher>();

        void OnReminderDue(object? sender, DateOnly day) => launcher.ShowForToday();

        scheduler.ReminderDue += OnReminderDue;
        ct.Register(() =>
        {
            scheduler.ReminderDue -= OnReminderDue;
            scheduler.Shutdown();
        });
        scheduler.Start();
        return Task.CompletedTask;
    }

    // 🔵 Intent: One tray entry to open the popup on demand.
    public IReadOnlyList<ModuleCommand> GetTrayCommands(IServiceProvider services)
    {
        var launcher = services.GetRequiredService<IReportPopupLauncher>();
        return [new ModuleCommand("Nhập báo cáo ngay", launcher.ShowForToday)];
    }
}
