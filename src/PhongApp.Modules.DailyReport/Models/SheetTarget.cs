using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.Models;

/// <summary>The located Google Sheet cell for today's report.</summary>
public sealed record SheetTarget(string SpreadsheetId, string TabName, string CellA1)
{
    /// <summary>A1 range with the tab quoted, e.g. <c>'2026-12'!F7</c>.</summary>
    public string RangeA1 => $"{A1Notation.QuoteTab(TabName)}!{CellA1}";
}
