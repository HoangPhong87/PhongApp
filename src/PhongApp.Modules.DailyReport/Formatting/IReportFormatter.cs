using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.Formatting;

/// <summary>Builds the texts derived from a daily report (Sheet cell, clipboard, Excel summary).</summary>
public interface IReportFormatter
{
    /// <summary>Text written to the Google Sheet cell. Throws <see cref="ArgumentException"/> if a template lacks its placeholder.</summary>
    string FormatSheetText(DailyReportData report, string reportTemplate, string sentenceTemplate);

    /// <summary>The Sheet text followed by a blank line and one "ticket — h:mm" line per entry.</summary>
    string FormatClipboardText(DailyReportData report, string sheetText);

    /// <summary>One-line summary of the Excel write, e.g. "#282511 → 4:00, #282512 → 1:30 (ngày 03)".</summary>
    string FormatExcelSummary(DailyReportData report);
}
