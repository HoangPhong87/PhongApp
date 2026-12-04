namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Keeps the unsent popup rows while the app runs (not persisted).</summary>
public interface IReportDraftStore
{
    /// <summary>The draft for <paramref name="day"/>, or null if there is none (or it is for another day).</summary>
    ReportDraft? Find(DateOnly day);

    void Save(ReportDraft draft);

    void Clear();
}
