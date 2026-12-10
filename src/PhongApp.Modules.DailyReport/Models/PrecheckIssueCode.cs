namespace PhongApp.Modules.DailyReport.Models;

/// <summary>Machine-readable reason of a <see cref="PrecheckIssue"/> (drives retry and "Chỉ ghi Excel").</summary>
public enum PrecheckIssueCode
{
    // Google Sheet
    SheetNotConfigured,
    InvalidSpreadsheetUrl,
    GoogleForbidden,
    BrowserUnavailable,
    SpreadsheetNotFound,
    GoogleNetworkError,
    TabNotFound,
    DateColumnNotFound,
    DuplicateDateColumn,
    NameRowNotFound,
    DuplicateNameRow,
    SheetCellNotEmpty,
    SheetUnexpectedError,

    // Excel
    ExcelNotConfigured,
    TemplateNotFound,
    TargetFolderNotWritable,
    ExcelFileLocked,
    ExcelFileUnreadable,
    WorksheetNotFound,
    TotalRowNotFound,
    ExcelCellNotEmpty,
    NoteRowNotFound,
    ExcelNoteNotEmpty,
    ExcelUnexpectedError,
}
