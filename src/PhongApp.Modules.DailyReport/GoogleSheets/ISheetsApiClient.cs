namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Thin, mockable wrapper over the Google Sheets API. Every failure is a <see cref="SheetsApiException"/>.</summary>
public interface ISheetsApiClient
{
    /// <summary>Titles of all tabs (spreadsheets.get, fields=sheets.properties.title).</summary>
    Task<IReadOnlyList<string>> GetSheetTitlesAsync(string spreadsheetId, CancellationToken ct);

    /// <summary>Formatted values of several A1 ranges in one call (values.batchGet, FORMATTED_VALUE, ROWS).</summary>
    Task<IReadOnlyList<SheetValues>> BatchGetFormattedAsync(string spreadsheetId, IReadOnlyList<string> rangesA1, CancellationToken ct);

    /// <summary>Formatted value of one cell; null or "" means empty.</summary>
    Task<string?> GetCellAsync(string spreadsheetId, string rangeA1, CancellationToken ct);

    /// <summary>Writes text as-is (valueInputOption=RAW: no formula or number parsing).</summary>
    Task UpdateCellRawAsync(string spreadsheetId, string rangeA1, string text, CancellationToken ct);
}
