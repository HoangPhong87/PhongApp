using System.Globalization;
using ClosedXML.Excel;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>Decides whether an hours cell may be written (shared by the pre-check and the write re-verification).</summary>
internal static class TimesheetCellCheck
{
    // 🔵 Intent: PRD rule "never overwrite": a non-empty hours cell is an ExcelCellNotEmpty issue naming the cell,
    //    the ticket, the day and what is already there. Returns null when the cell may be written.
    public static PrecheckIssue? NotEmptyIssue(IXLCell cell, string ticket, int day)
    {
        if (DescribeExisting(cell) is not { } existing)
        {
            return null;
        }

        var address = cell.Address.ToStringRelative();
        return new PrecheckIssue(
            IssueTarget.Excel,
            PrecheckIssueCode.ExcelCellNotEmpty,
            string.Create(CultureInfo.InvariantCulture, $"Ô {address} — ticket {ticket}, ngày {day:00} — đã có {existing}"),
            address);
    }

    // 🟡 Intent: Conservative: blank or a number/time equal to 0 is empty; anything else (hours, text, formula,
    //    boolean, error) blocks the write. Returns the text shown to the user, or null when the cell is empty.
    private static string? DescribeExisting(IXLCell cell)
    {
        if (cell.HasFormula)
        {
            return "công thức";
        }

        var value = cell.Value;
        if (value.IsBlank)
        {
            return null;
        }

        if (value.IsNumber || value.IsTimeSpan || value.IsDateTime)
        {
            var days = value.GetUnifiedNumber();
            if (days == 0)
            {
                return null;
            }

            return days > 0
                ? HoursText.ToHmm((decimal)days * 24m)
                : days.ToString(CultureInfo.InvariantCulture);
        }

        if (value.IsText)
        {
            var text = value.GetText();
            return text.Length == 0 ? null : $"\"{text}\"";
        }

        return value.ToString(CultureInfo.InvariantCulture);
    }
}
