namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>A categorized Google Sheets failure; callers map <see cref="Kind"/> to a result and never show the raw detail.</summary>
public sealed class SheetsApiException : Exception
{
    // 🟡 Intent: The kind drives the user message; the detail is for logs only.
    public SheetsApiException(SheetsApiErrorKind kind, string? detail, Exception? inner = null)
        : base(detail ?? kind.ToString(), inner)
    {
        Kind = kind;
    }

    public SheetsApiException()
        : this(SheetsApiErrorKind.Unknown, null)
    {
    }

    public SheetsApiException(string message)
        : this(SheetsApiErrorKind.Unknown, message)
    {
    }

    public SheetsApiException(string message, Exception innerException)
        : this(SheetsApiErrorKind.Unknown, message, innerException)
    {
    }

    public SheetsApiErrorKind Kind { get; }
}
