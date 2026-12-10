namespace PhongApp.Modules.DailyReport.Models;

/// <summary>Leave note to write into the Note row of the timesheet (row before any ticket row is inserted).</summary>
public sealed record ExcelNoteWrite(int Row, string CellAddress, string Text);
