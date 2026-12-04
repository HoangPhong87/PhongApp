namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>A range read row by row (majorDimension ROWS); empty or non-text cells are converted to strings.</summary>
public sealed record SheetValues(string Range, IReadOnlyList<IReadOnlyList<string>> Rows);
