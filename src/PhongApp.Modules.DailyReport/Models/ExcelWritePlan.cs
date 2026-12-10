namespace PhongApp.Modules.DailyReport.Models;

/// <summary>What the Excel write will do, computed by the read-only pre-check.</summary>
public sealed record ExcelWritePlan(
    string FilePath,
    bool CreateFromTemplate,
    string? TemplatePath,
    DateOnly Date,
    int DayColumn,
    IReadOnlyList<ExcelCellWrite> ExistingRowWrites,
    IReadOnlyList<ReportEntry> NewRows,
    ExcelNoteWrite? NoteWrite = null);
