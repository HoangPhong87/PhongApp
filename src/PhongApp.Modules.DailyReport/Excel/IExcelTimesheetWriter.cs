using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>Checks and writes the report hours into the monthly Excel timesheet (PRD F8, F9).</summary>
public interface IExcelTimesheetWriter
{
    /// <summary>Read-only: the write plan, or every issue that blocks writing. Never modifies a file.</summary>
    ExcelPrecheckResult Precheck(DailyReportData report, ExcelSettings settings);

    /// <summary>Applies a plan produced by <see cref="Precheck"/>.</summary>
    ExcelWriteResult Write(ExcelWritePlan plan, ExcelSettings settings);
}
