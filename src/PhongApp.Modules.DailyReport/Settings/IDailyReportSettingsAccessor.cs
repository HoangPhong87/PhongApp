namespace PhongApp.Modules.DailyReport.Settings;

/// <summary>Typed access to the "dailyReport" settings section.</summary>
public interface IDailyReportSettingsAccessor
{
    /// <summary>Current settings; defaults when the section is missing or unreadable.</summary>
    DailyReportSettings Load();

    void Save(DailyReportSettings settings);

    /// <summary>Raised after any settings save (this section or another).</summary>
    event EventHandler? Changed;
}
