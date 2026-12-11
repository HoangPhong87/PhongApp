using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Finds and fills today's cell in the company Google Sheet (PRD F7).</summary>
public interface IGoogleSheetWriter
{
    /// <summary>Read-only: the cell at (person-name row × date column) of the month tab, or every issue that blocks writing.</summary>
    Task<SheetPrecheckResult> PrecheckAsync(DateOnly day, SheetSettings settings, CancellationToken ct);

    /// <summary>Re-reads the target cell and writes the text verbatim only if it is still empty.</summary>
    Task<SheetWriteResult> WriteAsync(SheetTarget target, string text, CancellationToken ct);
}
