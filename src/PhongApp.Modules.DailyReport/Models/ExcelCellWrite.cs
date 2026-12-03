namespace PhongApp.Modules.DailyReport.Models;

/// <summary>Hours to write into an existing task row of the timesheet.</summary>
public sealed record ExcelCellWrite(int Row, string CellAddress, string Ticket, decimal Hours);
