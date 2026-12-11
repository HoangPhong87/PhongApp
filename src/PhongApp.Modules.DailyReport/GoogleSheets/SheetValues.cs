namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>A range read row by row; every cell is its displayed text (empty cells are "").</summary>
public sealed record SheetValues(string Range, IReadOnlyList<IReadOnlyList<string>> Rows);
