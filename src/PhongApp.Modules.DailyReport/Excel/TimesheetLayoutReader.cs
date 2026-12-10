using System.Text;
using ClosedXML.Excel;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>Reads the structure of an opened timesheet workbook (PRD §5.2 steps 4–6). No file I/O.</summary>
public static class TimesheetLayoutReader
{
    // 🔵 Intent: Find the worksheet, the total row (label in the project or task column), the ticket rows above it and
    //    the Note row below it (optional: only needed when a leave is reported).
    //    Structural problems are returned as PrecheckIssue (expected business errors), never thrown.
    public static TimesheetLayoutResult Read(IXLWorkbook workbook, ExcelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(settings);

        var sheetName = settings.WorksheetName.Trim();
        if (!workbook.TryGetWorksheet(sheetName, out var sheet))
        {
            return Fail(PrecheckIssueCode.WorksheetNotFound, $"File Excel không có sheet '{sheetName}'");
        }

        var taskColumn = A1Notation.ColumnIndex(settings.TaskColumn.Trim());
        var projectColumn = A1Notation.ColumnIndex(settings.ProjectColumn.Trim());
        var firstDayColumn = A1Notation.ColumnIndex(settings.FirstDayColumn.Trim());
        var label = Normalize(settings.TotalRowLabel);

        var totalRow = FindLabelRow(sheet, settings.TaskStartRow, label, projectColumn, taskColumn);
        if (totalRow is null)
        {
            return Fail(
                PrecheckIssueCode.TotalRowNotFound,
                $"File Excel không đúng cấu trúc: không tìm thấy dòng '{settings.TotalRowLabel.Trim()}'");
        }

        var rows = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var row = settings.TaskStartRow; row < totalRow; row++)
        {
            var text = sheet.Cell(row, taskColumn).GetString().Trim();
            if (text.Length > 0)
            {
                rows.TryAdd(TicketNormalizer.ToMatchKey(text), row);
            }
        }

        var noteLabel = Normalize(settings.NoteRowLabel ?? "");
        var noteRow = noteLabel.Length == 0 ? null : FindLabelRow(sheet, totalRow.Value + 1, noteLabel, projectColumn, taskColumn);
        var layout = new TimesheetLayout(sheet.Name, settings.TaskStartRow, totalRow.Value, firstDayColumn, rows, noteRow);
        return new TimesheetLayoutResult(layout, null);
    }

    // 🟡 Intent: First row from startRow whose project or task cell is the label (total row, then the Note row below it).
    //    Compare trimmed, NFC-normalised text so a label typed with decomposed Vietnamese diacritics still matches.
    private static int? FindLabelRow(IXLWorksheet sheet, int startRow, string label, int projectColumn, int taskColumn)
    {
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        for (var row = startRow; row <= lastRow; row++)
        {
            if (Normalize(sheet.Cell(row, projectColumn).GetString()) == label
                || Normalize(sheet.Cell(row, taskColumn).GetString()) == label)
            {
                return row;
            }
        }

        return null;
    }

    private static string Normalize(string text) => text.Trim().Normalize(NormalizationForm.FormC);

    private static TimesheetLayoutResult Fail(PrecheckIssueCode code, string message) =>
        new(null, new PrecheckIssue(IssueTarget.Excel, code, message));
}
