namespace PhongApp.Modules.DailyReport.Settings;

/// <summary>The monthly local Excel timesheet.</summary>
public sealed record ExcelSettings
{
    /// <summary>Folder of the monthly files; empty = Excel not configured.</summary>
    public string Folder { get; init; } = "";

    /// <summary>File name with date formats in braces, e.g. 作業報告書_{yyyyMM}.xlsx.</summary>
    public string FileNamePattern { get; init; } = "作業報告書_{yyyyMM}.xlsx";

    /// <summary>Clean template copied when the month's file does not exist yet.</summary>
    public string TemplateFilePath { get; init; } = "";

    /// <summary>Project name written in new task rows (may be empty).</summary>
    public string DefaultProjectName { get; init; } = "";

    public string WorksheetName { get; init; } = "Báo cáo công việc";

    public string YearCell { get; init; } = "A3";

    public string MonthCell { get; init; } = "B3";

    public int TaskStartRow { get; init; } = 9;

    public string TaskColumn { get; init; } = "B";

    public string ProjectColumn { get; init; } = "A";

    /// <summary>Column of day 1; days 1..31 follow consecutively.</summary>
    public string FirstDayColumn { get; init; } = "C";

    public string TotalRowLabel { get; init; } = "Tổng thời gian";

    /// <summary>Label of the Note row below the total row; leave notes (AM休, 休み…) go there.</summary>
    public string NoteRowLabel { get; init; } = "Note";
}
