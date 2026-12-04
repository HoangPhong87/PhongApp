namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Google Sheets failure categories (PRD error table §5.3).</summary>
public enum SheetsApiErrorKind
{
    NotSignedIn,
    AuthExpired,
    Forbidden,
    NotFound,
    Network,
    Unknown,
}
