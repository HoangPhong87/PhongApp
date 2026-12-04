using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>Either the layout or the structural problem that prevents using the file.</summary>
public sealed record TimesheetLayoutResult(TimesheetLayout? Layout, PrecheckIssue? Issue);
