namespace PhongApp.Modules.DailyReport.Models;

/// <summary>One report row; <see cref="Ticket"/> is already output-normalized (half-width #).</summary>
public sealed record ReportEntry(string Ticket, decimal Hours);
