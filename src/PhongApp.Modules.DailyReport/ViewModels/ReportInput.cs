using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>
/// Everything typed in the popup: the ticket rows, the fixed row (label from settings, empty = none) and the leave.
/// </summary>
public sealed record ReportInput(
    IReadOnlyList<EntryInput> Rows,
    string FixedLabel = "",
    string FixedHoursText = "",
    LeaveKind Leave = LeaveKind.None,
    string LeaveHoursText = "");
