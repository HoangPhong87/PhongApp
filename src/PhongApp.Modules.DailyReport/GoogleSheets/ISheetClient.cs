namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Mockable access to the company Google Sheet (implemented by <see cref="PublicSheetClient"/>: public CSV reads, browser typing). Every failure is a <see cref="SheetAccessException"/>.</summary>
public interface ISheetClient
{
    /// <summary>Titles of all tabs, in sheet order.</summary>
    Task<IReadOnlyList<string>> GetTabTitlesAsync(string spreadsheetId, CancellationToken ct);

    /// <summary>The whole tab as displayed, row by row; row 0 is sheet row 1, cell 0 is column A (rows may be short).</summary>
    Task<IReadOnlyList<IReadOnlyList<string>>> ReadTabAsync(string spreadsheetId, string tab, CancellationToken ct);

    /// <summary>Formatted value of one cell; null or "" means empty.</summary>
    Task<string?> GetCellAsync(string spreadsheetId, string rangeA1, CancellationToken ct);

    /// <summary>Writes text verbatim into an empty cell (never parsed as a formula, number or date).</summary>
    Task WriteEmptyCellAsync(string spreadsheetId, string rangeA1, string text, CancellationToken ct);
}
