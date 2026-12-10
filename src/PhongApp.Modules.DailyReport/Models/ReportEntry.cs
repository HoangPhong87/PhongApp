namespace PhongApp.Modules.DailyReport.Models;

/// <summary>
/// One report row as typed (trimmed). <see cref="IsFixed"/> marks the fixed first row, which is written verbatim.
/// </summary>
public sealed record ReportEntry(string Ticket, decimal Hours, WorkAction Action = WorkAction.Task, bool IsFixed = false);
