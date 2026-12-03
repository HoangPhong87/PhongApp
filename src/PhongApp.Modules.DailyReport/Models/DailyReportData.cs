namespace PhongApp.Modules.DailyReport.Models;

/// <summary>The report for one day (named to avoid clashing with the DailyReport namespace).</summary>
public sealed record DailyReportData(DateOnly Date, IReadOnlyList<ReportEntry> Entries);
