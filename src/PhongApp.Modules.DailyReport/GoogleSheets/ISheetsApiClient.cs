namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Mockable access to the company Google Sheet (implemented by <see cref="PublicSheetClient"/>: public CSV reads, browser typing). Every failure is a <see cref="SheetAccessException"/>.</summary>
public interface ISheetsApiClient
{
    /// <summary>Titles of all tabs, in sheet order.</summary>
    Task<IReadOnlyList<string>> GetSheetTitlesAsync(string spreadsheetId, CancellationToken ct);

    /// <summary>Displayed values of several A1 ranges (a whole row or a whole column), row by row.</summary>
    Task<IReadOnlyList<SheetValues>> BatchGetFormattedAsync(string spreadsheetId, IReadOnlyList<string> rangesA1, CancellationToken ct);

    /// <summary>Formatted value of one cell; null or "" means empty.</summary>
    Task<string?> GetCellAsync(string spreadsheetId, string rangeA1, CancellationToken ct);

    /// <summary>Writes text verbatim into an empty cell (never parsed as a formula, number or date).</summary>
    Task UpdateCellRawAsync(string spreadsheetId, string rangeA1, string text, CancellationToken ct);
}
