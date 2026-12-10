using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Formatting;

/// <summary>Builds the texts derived from a daily report (Sheet cell, clipboard, Excel summary).</summary>
public interface IReportFormatter
{
    /// <summary>
    /// Text written to the Google Sheet cell; "" when there is no work line (leave only → the Sheet is skipped).
    /// Throws <see cref="ArgumentException"/> if a template lacks its placeholder.
    /// </summary>
    string FormatSheetText(DailyReportData report, DailyReportSettings settings);

    /// <summary>The Sheet text, a blank line, one "task — h:mm" line per entry, then the leave note.</summary>
    string FormatClipboardText(DailyReportData report, string sheetText);

    /// <summary>One-line summary of the Excel write, e.g. "#282511 → 4:00, Note: AM休 (ngày 03)".</summary>
    string FormatExcelSummary(DailyReportData report);
}
