namespace PhongApp.Modules.DailyReport.Models;

/// <summary>
/// The report for one day (named to avoid clashing with the DailyReport namespace). <see cref="LeaveNote"/> goes only
/// to the Excel Note row; empty = no leave.
/// </summary>
public sealed record DailyReportData(DateOnly Date, IReadOnlyList<ReportEntry> Entries, string LeaveNote = "");
