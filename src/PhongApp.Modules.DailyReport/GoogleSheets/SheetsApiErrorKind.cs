namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Google Sheets failure categories (PRD error table §5.3, public-sheet access without sign-in).</summary>
public enum SheetsApiErrorKind
{
    /// <summary>The sheet is not shared publicly, or anonymous users may only view it.</summary>
    Forbidden,
    NotFound,
    Network,

    /// <summary>Neither Google Chrome nor Microsoft Edge could be started to type into the sheet.</summary>
    BrowserUnavailable,
    Unknown,
}
