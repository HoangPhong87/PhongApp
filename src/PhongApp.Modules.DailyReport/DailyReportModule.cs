using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using PhongApp.Core.Modules;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Scheduling;
using PhongApp.Modules.DailyReport.ViewModels;
using PhongApp.Modules.DailyReport.Views;

namespace PhongApp.Modules.DailyReport;

// 🔵 Intent: Daily report module: settings tab (task 014), popup from the scheduler and the tray (task 013).
public sealed class DailyReportModule : IAppModule
{
    public string Id => "daily-report";

    public string Title => "Báo cáo hàng ngày";

    public int Order => 10;

    public void ConfigureServices(IServiceCollection services) => services.AddDailyReport();

    // 🔵 Intent: The tab (S2) is the settings form; values are loaded once when the view is created.
    public FrameworkElement CreateView(IServiceProvider services)
    {
        var viewModel = services.GetRequiredService<DailyReportSettingsViewModel>();
        viewModel.LoadCommand.Execute(null);
        return new DailyReportView { DataContext = viewModel };
    }

    // 🔵 Intent: Reminder → popup, then start the scheduler. 🟡 On host stop (ct) the handler is removed and the
    //    scheduler shut down so no popup appears while the app exits. Google sign-in files from before 1.1.0 are deleted first.
    public Task OnStartedAsync(IServiceProvider services, CancellationToken ct)
    {
        services.GetRequiredService<ILeftoverGoogleFiles>().Delete();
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
