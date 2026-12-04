using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>Adds rows for tickets that are not in the timesheet yet (PRD §5.2 steps 8–9).</summary>
public static partial class TimesheetRowInserter
{
    private const int DaysInLongestMonth = 31;

    // 🔵 Intent: Insert directly above the total row, copy the last task row's look, write project + ticket, then
    //    extend the total-row SUMs to the new last task row. Hours are written by the caller (task 019).
    public static RowInsertResult InsertTicketRows(
        IXLWorksheet sheet, TimesheetLayout layout, IReadOnlyList<ReportEntry> newRows, ExcelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(newRows);
        ArgumentNullException.ThrowIfNull(settings);

        if (newRows.Count == 0)
        {
            return new RowInsertResult([], layout.TotalRow, []);
        }

        var firstNewRow = layout.TotalRow;
        var templateRow = layout.TotalRow - 1;
        var lastColumn = Math.Max(
            sheet.LastColumnUsed()?.ColumnNumber() ?? 0,
            layout.FirstDayColumn + DaysInLongestMonth - 1);

        sheet.Row(layout.TotalRow).InsertRowsAbove(newRows.Count);
        var newTotalRow = layout.TotalRow + newRows.Count;
        var newRowNumbers = Enumerable.Range(firstNewRow, newRows.Count).ToList();

        CopyRowFormat(sheet, templateRow, newRowNumbers, lastColumn);
        ExtendDataValidations(sheet, templateRow, firstNewRow, newTotalRow - 1);
        WriteTicketCells(sheet, newRowNumbers, newRows, settings);
        var warnings = ExtendTotalFormulas(sheet, newTotalRow);

        return new RowInsertResult(newRowNumbers, newTotalRow, warnings);
    }

    // 🔵 Intent: Explicit copy (ClosedXML's propagation is not relied on): style per cell and the row height.
    private static void CopyRowFormat(IXLWorksheet sheet, int templateRow, List<int> rows, int lastColumn)
    {
        var height = sheet.Row(templateRow).Height;
        foreach (var row in rows)
        {
            sheet.Row(row).Height = height;
            for (var column = 1; column <= lastColumn; column++)
            {
                sheet.Cell(row, column).Style = sheet.Cell(templateRow, column).Style;
            }
        }
    }

    // 🟡 Intent: A validation range ending on the last task row is not grown by an insert below it, so the same
    //    columns are added for the new rows (the hours cells keep their decimal validation).
    private static void ExtendDataValidations(IXLWorksheet sheet, int templateRow, int firstNewRow, int lastNewRow)
    {
        foreach (var validation in sheet.DataValidations.ToList())
        {
            var additions = validation.Ranges
                .Select(r => r.RangeAddress)
                .Where(a => a.FirstAddress.RowNumber <= templateRow && a.LastAddress.RowNumber == templateRow)
                .Select(a => sheet.Range(firstNewRow, a.FirstAddress.ColumnNumber, lastNewRow, a.LastAddress.ColumnNumber))
                .ToList();
            foreach (var range in additions)
            {
                validation.AddRange(range);
            }
        }
    }

    private static void WriteTicketCells(IXLWorksheet sheet, List<int> rows, IReadOnlyList<ReportEntry> entries, ExcelSettings settings)
    {
        var taskColumn = A1Notation.ColumnIndex(settings.TaskColumn.Trim());
        var projectColumn = A1Notation.ColumnIndex(settings.ProjectColumn.Trim());
        var project = settings.DefaultProjectName?.Trim() ?? "";

        for (var i = 0; i < rows.Count; i++)
        {
            if (project.Length > 0)
            {
                sheet.Cell(rows[i], projectColumn).Value = project;
            }

            sheet.Cell(rows[i], taskColumn).Value = entries[i].Ticket;
        }
    }

    // 🔵 Intent: Cells are re-read at the new total row (old IXLCell references are stale after the insert).
    //    A simple SUM(Xa:Yb) keeps its start and ends at the last task row; any other formula is reported.
    private static List<string> ExtendTotalFormulas(IXLWorksheet sheet, int totalRow)
    {
        var warnings = new List<string>();
        foreach (var cell in sheet.Row(totalRow).CellsUsed(c => c.HasFormula))
        {
            var match = SumPattern().Match(cell.FormulaA1);
            if (!match.Success)
            {
                warnings.Add(cell.Address.ToStringRelative());
                continue;
            }

            var lastTaskRow = (totalRow - 1).ToString(CultureInfo.InvariantCulture);
            cell.FormulaA1 = $"SUM({match.Groups["c1"].Value}{match.Groups["r1"].Value}:{match.Groups["c2"].Value}{lastTaskRow})";
        }

        return warnings;
    }

    [GeneratedRegex(@"^\s*=?SUM\(\s*(?<c1>\$?[A-Z]+)(?<r1>\$?\d+)\s*:\s*(?<c2>\$?[A-Z]+)\$?\d+\s*\)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SumPattern();
}
