using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>
/// Validation of all popup rows: one <see cref="RowError"/> per row, a form-level error, and the entries
/// built from the rows that are individually valid (used for the preview and the submit).
/// </summary>
public sealed record EntryValidationResult(IReadOnlyList<RowError> RowErrors, string? FormError, IReadOnlyList<ReportEntry> Entries)
{
    public bool IsValid => FormError is null && RowErrors.All(e => e.TicketError is null && e.HoursError is null);
}
