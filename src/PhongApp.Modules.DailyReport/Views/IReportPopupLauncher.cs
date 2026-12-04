namespace PhongApp.Modules.DailyReport.Views;

/// <summary>Opens the report popup for today; at most one popup exists at a time.</summary>
public interface IReportPopupLauncher
{
    /// <summary>Opens the popup, or brings the open one to the front. Safe to call from any thread.</summary>
    void ShowForToday();
}
