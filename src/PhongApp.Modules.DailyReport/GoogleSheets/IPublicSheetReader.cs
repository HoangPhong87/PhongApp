namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>
/// Reads a Google Sheet shared as "anyone with the link" without signing in. Every failure is a
/// <see cref="SheetsApiException"/>; a sheet that is not shared publicly is <see cref="SheetsApiErrorKind.Forbidden"/>.
/// </summary>
public interface IPublicSheetReader
{
    /// <summary>Titles and gids of all tabs, in sheet order.</summary>
    Task<IReadOnlyList<PublicSheetTab>> GetTabsAsync(string spreadsheetId, CancellationToken ct);

    /// <summary>The whole tab as displayed (CSV export), row by row; row 0 is sheet row 1, cell 0 is column A.</summary>
    Task<IReadOnlyList<IReadOnlyList<string>>> ReadTabAsync(string spreadsheetId, string gid, CancellationToken ct);
}
