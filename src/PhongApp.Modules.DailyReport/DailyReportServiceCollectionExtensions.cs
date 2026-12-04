using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PhongApp.Core.Settings;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Scheduling;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Submit;
using PhongApp.Modules.DailyReport.ViewModels;
using PhongApp.Modules.DailyReport.Views;

namespace PhongApp.Modules.DailyReport;

/// <summary>Service registrations of the daily report module.</summary>
public static class DailyReportServiceCollectionExtensions
{
    // 🔵 Intent: Lifetimes from task 013: singletons for shared state (settings, scheduler, draft, launcher), a new
    //    popup ViewModel per show; the tab ViewModel is a singleton like its view. 🟡 The submitter placeholder uses TryAdd so task 024's registration replaces it.
    public static IServiceCollection AddDailyReport(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IDailyReportSettingsAccessor, DailyReportSettingsAccessor>();
        services.AddSingleton<IReportTimeSetting, ReportTimeSetting>();
        services.AddSingleton<IReportFormatter, ReportFormatter>();
        services.AddSingleton<IReportScheduler, ReportScheduler>();
        services.AddSingleton<IReportDraftStore, InMemoryReportDraftStore>();
        services.TryAddSingleton<IDailyReportSubmitter, PendingReportSubmitter>();
        services.AddTransient<ReportPopupViewModel>();
        services.AddSingleton<IReportPopupLauncher, ReportPopupLauncher>();
        services.AddSingleton<DailyReportSettingsViewModel>();
        services.AddSingleton<IGoogleAuthorizationBroker, GoogleAuthorizationBroker>();
        services.AddSingleton<IGoogleAuthService, GoogleAuthService>();
        return services;
    }
}
