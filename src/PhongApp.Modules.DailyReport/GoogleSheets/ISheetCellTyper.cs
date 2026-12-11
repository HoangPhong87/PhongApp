namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>
/// Types text into one cell of a Google Sheet that anyone with the link can edit, through a browser without
/// signing in. Failures are <see cref="SheetAccessException"/>s.
/// </summary>
public interface ISheetCellTyper
{
    /// <summary>
    /// Opens the tab, selects <paramref name="cellA1"/> (e.g. "F12") and types <paramref name="text"/> ("\n" = line
    /// break inside the cell). Returns false without typing when the cell is not empty.
    /// </summary>
    Task<bool> TypeIntoEmptyCellAsync(string spreadsheetId, string gid, string cellA1, string text, CancellationToken ct);
}
