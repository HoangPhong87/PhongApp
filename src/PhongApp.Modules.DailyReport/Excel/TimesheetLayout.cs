namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>
/// Where things are in the monthly timesheet: task rows are <see cref="TaskStartRow"/>..<see cref="TotalRow"/>-1,
/// <see cref="TaskRowsByKey"/> maps a ticket match key to its row, <see cref="NoteRow"/> is the Note row below the
/// total row (null = none), columns are 1-based.
/// </summary>
public sealed record TimesheetLayout(
    string WorksheetName,
    int TaskStartRow,
    int TotalRow,
    int FirstDayColumn,
    IReadOnlyDictionary<string, int> TaskRowsByKey,
    int? NoteRow = null)
{
    /// <summary>1-based column of day-of-month <paramref name="day"/> (1 → C, 31 → AG with the default layout).</summary>
    public int DayColumn(int day) => FirstDayColumn + day - 1;
}
