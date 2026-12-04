namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Rows typed for <paramref name="Date"/>, kept when the popup is closed without submitting.</summary>
public sealed record ReportDraft(DateOnly Date, IReadOnlyList<EntryInput> Rows);
