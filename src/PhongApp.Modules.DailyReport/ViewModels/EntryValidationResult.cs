using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>
/// Validation of the popup: one <see cref="RowError"/> per row, a form-level error, the entries built from the
/// valid rows (fixed row first; used for the preview and the submit), the leave note and the fixed/leave hour errors.
/// </summary>
public sealed record EntryValidationResult(
    IReadOnlyList<RowError> RowErrors,
    string? FormError,
    IReadOnlyList<ReportEntry> Entries,
    string LeaveNote = "",
    string? FixedHoursError = null,
    string? LeaveHoursError = null)
{
    /// <summary>No error anywhere and something to report (an entry with hours or a leave).</summary>
    public bool IsValid =>
        FormError is null
        && FixedHoursError is null
        && LeaveHoursError is null
        && RowErrors.All(e => e.TicketError is null && e.HoursError is null)
        && (Entries.Count > 0 || LeaveNote.Length > 0);
}
