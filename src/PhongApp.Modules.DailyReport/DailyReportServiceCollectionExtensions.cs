using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using PhongApp.Core.Settings;
using PhongApp.Modules.DailyReport.Excel;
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
    // 🔵 Intent: Lifetimes from task 013: singletons for shared state (settings, scheduler, draft, launcher, recent
    //    tickets) and the stateless writers; a new popup ViewModel per show; the tab ViewModel is a singleton like its view.
    public static IServiceCollection AddDailyReport(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IDailyReportSettingsAccessor, DailyReportSettingsAccessor>();
        services.AddSingleton<IReportTimeSetting, ReportTimeSetting>();
        services.AddSingleton<IReportFormatter, ReportFormatter>();
        services.AddSingleton<IReportScheduler, ReportScheduler>();
        services.AddSingleton<IReportDraftStore, InMemoryReportDraftStore>();
        services.AddSingleton<IRecentTicketsStore, JsonRecentTicketsStore>();
        services.AddTransient<ReportPopupViewModel>();
        services.AddSingleton<IReportPopupLauncher, ReportPopupLauncher>();
        services.AddSingleton<DailyReportSettingsViewModel>();
        services.AddSingleton<IExcelFileLocator, ExcelFileLocator>();
        services.AddSingleton<IExcelBackupService, ExcelBackupService>();
        services.AddSingleton<IExcelTimesheetWriter, ExcelTimesheetWriter>();
        services.AddSingleton<IPublicSheetReader>(_ => new PublicSheetReader(new HttpClient { Timeout = TimeSpan.FromSeconds(30) }));
        services.AddSingleton<ISheetCellTyper, PlaywrightSheetCellTyper>();
        services.AddSingleton<ISheetsApiClient, PublicSheetClient>();
        services.AddSingleton<IGoogleSheetWriter, GoogleSheetWriter>();
        services.AddSingleton<IDailyReportSubmitter, DailyReportSubmitter>();
        services.AddSingleton<ILeftoverGoogleFiles, LeftoverGoogleFiles>();
        return services;
    }
}
