using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.Settings;

/// <summary>Validates the daily report settings (F4). Empty URL / folder / template path = not configured, which is allowed.</summary>
public static partial class DailyReportSettingsValidator
{
    private static readonly DateOnly _sampleDate = new(2026, 12, 31);

    // 🔵 Intent: F4 rules; every problem is reported (not only the first) in a stable field order.
    public static IReadOnlyList<SettingsError> Validate(DailyReportSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var errors = new List<SettingsError>();

        if (!Contains(settings.Template, "{tickets}"))
        {
            errors.Add(new("Template", "Template phải chứa {tickets}"));
        }

        if (!Contains(settings.TicketSentenceTemplate, "{ticket}"))
        {
            errors.Add(new("TicketSentenceTemplate", "Mẫu câu cho ticket phải chứa {ticket}"));
        }

        if (!Contains(settings.ResearchSentenceTemplate, "{ticket}"))
        {
            errors.Add(new("ResearchSentenceTemplate", "Mẫu câu 調査 phải chứa {ticket}"));
        }

        if (!Contains(settings.TicketFormat, "{value}"))
        {
            errors.Add(new("TicketFormat", "Định dạng ticket phải chứa {value}"));
        }

        if (!Contains(settings.BugFormat, "{value}"))
        {
            errors.Add(new("BugFormat", "Định dạng bug phải chứa {value}"));
        }

        ValidateSheet(settings.Sheet, errors);
        ValidateExcel(settings.Excel, errors);
        return errors;
    }

    private static void ValidateSheet(SheetSettings sheet, List<SettingsError> errors)
    {
        if (!string.IsNullOrWhiteSpace(sheet.SpreadsheetUrl))
        {
            if (!SpreadsheetUrlParser.TryGetId(sheet.SpreadsheetUrl, out _))
            {
                errors.Add(new("SpreadsheetUrl", "Link Google Sheet không hợp lệ (cần dạng https://docs.google.com/spreadsheets/d/...)"));
            }

            if (string.IsNullOrWhiteSpace(sheet.PersonName))
            {
                errors.Add(new("PersonName", "Hãy nhập tên của bạn đúng như trong cột tên của Sheet"));
            }
        }

        if (!IsDateFormat(sheet.TabNameFormat))
        {
            errors.Add(new("TabNameFormat", "Định dạng tên tab không hợp lệ (ví dụ yyyy-MM)"));
        }

        if (sheet.HeaderRow < 1)
        {
            errors.Add(new("HeaderRow", "Dòng tiêu đề ngày phải từ 1 trở lên"));
        }

        AddIfNotColumn(errors, "NameColumn", sheet.NameColumn, "Cột tên");

        if (!IsDateFormat(sheet.DateHeaderFormat))
        {
            errors.Add(new("DateHeaderFormat", "Định dạng ngày ở dòng tiêu đề không hợp lệ (ví dụ MM/dd)"));
        }
    }

    private static void ValidateExcel(ExcelSettings excel, List<SettingsError> errors)
    {
        if (!IsXlsxFileNamePattern(excel.FileNamePattern))
        {
            errors.Add(new("FileNamePattern", "Mẫu tên file phải là tên file .xlsx hợp lệ (ví dụ 作業報告書_{yyyyMM}.xlsx)"));
        }

        if (string.IsNullOrWhiteSpace(excel.WorksheetName))
        {
            errors.Add(new("WorksheetName", "Hãy nhập tên sheet trong file Excel"));
        }

        AddIfNotCell(errors, "YearCell", excel.YearCell, "Ô năm");
        AddIfNotCell(errors, "MonthCell", excel.MonthCell, "Ô tháng");

        if (excel.TaskStartRow < 1)
        {
            errors.Add(new("TaskStartRow", "Dòng bắt đầu của task phải từ 1 trở lên"));
        }

        AddIfNotColumn(errors, "TaskColumn", excel.TaskColumn, "Cột task");
        AddIfNotColumn(errors, "ProjectColumn", excel.ProjectColumn, "Cột dự án");
        AddIfNotColumn(errors, "FirstDayColumn", excel.FirstDayColumn, "Cột ngày 1");

        if (string.IsNullOrWhiteSpace(excel.TotalRowLabel))
        {
            errors.Add(new("TotalRowLabel", "Hãy nhập nhãn của dòng tổng"));
        }

        if (string.IsNullOrWhiteSpace(excel.NoteRowLabel))
        {
            errors.Add(new("NoteRowLabel", "Hãy nhập nhãn của dòng Note"));
        }
    }

    private static bool Contains(string? text, string placeholder) =>
        text?.Contains(placeholder, StringComparison.Ordinal) == true;

    private static void AddIfNotColumn(List<SettingsError> errors, string field, string? value, string label)
    {
        if (!A1Notation.TryColumnIndex(value?.Trim(), out _))
        {
            errors.Add(new(field, $"{label} phải là chữ cái của cột (ví dụ B)"));
        }
    }

    private static void AddIfNotCell(List<SettingsError> errors, string field, string? value, string label)
    {
        if (!A1Notation.TryParseCell(value?.Trim(), out _, out _))
        {
            errors.Add(new(field, $"{label} phải là địa chỉ ô (ví dụ A3)"));
        }
    }

    // 🟡 Intent: A format is valid when it formats a sample date into non-empty text (time specifiers throw for DateOnly).
    private static bool IsDateFormat(string? format)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            return false;
        }

        try
        {
            return _sampleDate.ToString(format, CultureInfo.InvariantCulture).Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    // 🟡 Intent: Render "{format}" parts with a sample date; the result must be a plain file name ending in .xlsx.
    private static bool IsXlsxFileNamePattern(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        string fileName;
        try
        {
            fileName = Placeholder().Replace(pattern, m => _sampleDate.ToString(m.Groups[1].Value, CultureInfo.InvariantCulture));
        }
        catch (FormatException)
        {
            return false;
        }

        return fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)
            && fileName.Length > ".xlsx".Length
            && fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }

    [GeneratedRegex(@"\{([^{}]+)\}")]
    private static partial Regex Placeholder();
}
