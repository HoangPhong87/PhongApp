namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>A categorized Google Sheets failure; callers map <see cref="Kind"/> to a result and never show the raw detail.</summary>
public sealed class SheetAccessException : Exception
{
    // 🟡 Intent: The kind drives the user message; the detail is for logs only.
    public SheetAccessException(SheetErrorKind kind, string? detail, Exception? inner = null)
        : base(detail ?? kind.ToString(), inner)
    {
        Kind = kind;
    }

    public SheetAccessException()
        : this(SheetErrorKind.Unknown, null)
    {
    }

    public SheetAccessException(string message)
        : this(SheetErrorKind.Unknown, message)
    {
    }

    public SheetAccessException(string message, Exception innerException)
        : this(SheetErrorKind.Unknown, message, innerException)
    {
    }

    public SheetErrorKind Kind { get; }
}
