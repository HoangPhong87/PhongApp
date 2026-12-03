namespace PhongApp.Modules.DailyReport.Settings;

/// <summary>Where today's text goes in the company Google Sheet.</summary>
public sealed record SheetSettings
{
    /// <summary>Full spreadsheet link; empty = Google Sheet not configured.</summary>
#pragma warning disable CA1056 // Stored as typed by the user; parsed by SpreadsheetUrlParser.
    public string SpreadsheetUrl { get; init; } = "";
#pragma warning restore CA1056

    /// <summary>The user's name exactly as in the name column.</summary>
    public string PersonName { get; init; } = "";

    /// <summary>Monthly tab name, as a date format (e.g. yyyy-MM → 2026-12).</summary>
    public string TabNameFormat { get; init; } = "yyyy-MM";

    /// <summary>1-based row holding the date headers.</summary>
    public int HeaderRow { get; init; } = 1;

    public string NameColumn { get; init; } = "B";

    /// <summary>Date header text, as a date format (e.g. MM/dd → 12/03).</summary>
    public string DateHeaderFormat { get; init; } = "MM/dd";
}
