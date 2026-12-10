using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Everything typed for <paramref name="Date"/>, kept when the popup is closed without submitting.</summary>
public sealed record ReportDraft(
    DateOnly Date,
    IReadOnlyList<EntryInput> Rows,
    string FixedHoursText = "",
    LeaveKind Leave = LeaveKind.None,
    string LeaveHoursText = "");
