using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>Finds the monthly timesheet file for a report day.</summary>
public interface IExcelFileLocator
{
    /// <summary>
    /// Full path of the file for <paramref name="day"/>: date formats in braces (e.g. {yyyy}, {yyyyMM}) are filled in
    /// the folder and the file name pattern, and environment variables in the folder are expanded.
    /// Throws <see cref="ArgumentException"/> when the folder or pattern cannot produce a valid path.
    /// </summary>
    string ResolveFilePath(DateOnly day, ExcelSettings settings);
}
