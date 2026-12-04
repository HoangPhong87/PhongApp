using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>ClosedXML-based <see cref="IExcelTimesheetWriter"/>.</summary>
public sealed partial class ExcelTimesheetWriter(
    IExcelFileLocator locator,
    IExcelBackupService backup,
    ILogger<ExcelTimesheetWriter> logger) : IExcelTimesheetWriter
{
    private readonly IExcelBackupService _backup = backup;

    // 🔵 Intent: Resolve the file (or the template for a new month), read the layout, and plan one cell per entry.
    //    Every conflicting cell is reported, not only the first. Nothing is created, written or backed up here.
    public ExcelPrecheckResult Precheck(DailyReportData report, ExcelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(settings);

        if (string.IsNullOrWhiteSpace(settings.Folder) || string.IsNullOrWhiteSpace(settings.FileNamePattern))
        {
            return Fail(PrecheckIssueCode.ExcelNotConfigured, "Chưa cấu hình file Excel chấm giờ (thư mục và mẫu tên file).");
        }

        string path;
        try
        {
            path = locator.ResolveFilePath(report.Date, settings);
        }
        catch (ArgumentException)
        {
            return Fail(PrecheckIssueCode.ExcelNotConfigured, "Thư mục hoặc mẫu tên file Excel không hợp lệ. Hãy kiểm tra lại cài đặt.");
        }

        var source = ChooseSource(path, settings, out var sourceIssue);
        if (sourceIssue is not null)
        {
            return Fail(sourceIssue);
        }

        using var workbook = TryOpen(source!.Value.Path, out var openIssue);
        if (workbook is null)
        {
            return Fail(openIssue!);
        }

        var layoutResult = TimesheetLayoutReader.Read(workbook, settings);
        if (layoutResult.Layout is not { } layout)
        {
            return Fail(layoutResult.Issue!);
        }

        return PlanWrites(report, workbook.Worksheet(layout.WorksheetName), layout, path, source.Value);
    }

    // 🔵 Intent: Implemented in task 019.
    public ExcelWriteResult Write(ExcelWritePlan plan, ExcelSettings settings) =>
        throw new NotImplementedException("Excel write is implemented in task 019.");

    private ExcelPrecheckResult PlanWrites(
        DailyReportData report, IXLWorksheet sheet, TimesheetLayout layout, string path, (string Path, bool FromTemplate) source)
    {
        var day = report.Date.Day;
        var column = layout.DayColumn(day);
        var writes = new List<ExcelCellWrite>();
        var newRows = new List<ReportEntry>();
        var issues = new List<PrecheckIssue>();

        foreach (var entry in report.Entries)
        {
            var ticket = TicketNormalizer.ToOutput(entry.Ticket);
            if (!layout.TaskRowsByKey.TryGetValue(TicketNormalizer.ToMatchKey(entry.Ticket), out var row))
            {
                newRows.Add(entry with { Ticket = ticket });
                continue;
            }

            var cell = sheet.Cell(row, column);
            var address = cell.Address.ToStringRelative();
            if (DescribeExisting(cell) is { } existing)
            {
                issues.Add(new PrecheckIssue(
                    IssueTarget.Excel,
                    PrecheckIssueCode.ExcelCellNotEmpty,
                    string.Create(CultureInfo.InvariantCulture, $"Ô {address} — ticket {ticket}, ngày {day:00} — đã có {existing}"),
                    address));
                LogIssue(logger, PrecheckIssueCode.ExcelCellNotEmpty, address);
                continue;
            }

            writes.Add(new ExcelCellWrite(row, address, ticket, entry.Hours));
        }

        if (issues.Count > 0)
        {
            return new ExcelPrecheckResult(null, issues);
        }

        var plan = new ExcelWritePlan(
            path, source.FromTemplate, source.FromTemplate ? source.Path : null, report.Date, column, writes, newRows);
        return new ExcelPrecheckResult(plan, []);
    }

    // 🔵 Intent: The month's file if it exists, otherwise the template (the file is created on write).
    //    🟡 A read-only file or a folder path that cannot exist (an ancestor is a file / drive missing) is reported
    //    as TargetFolderNotWritable without touching the disk.
    private static (string Path, bool FromTemplate)? ChooseSource(string path, ExcelSettings settings, out PrecheckIssue? issue)
    {
        issue = null;
        if (File.Exists(path))
        {
            try
            {
                if (FileLockProbe.IsLocked(path))
                {
                    issue = Issue(PrecheckIssueCode.ExcelFileLocked, "File Excel đang mở. Hãy đóng file Excel rồi bấm Thử lại.");
                    return null;
                }
            }
            catch (UnauthorizedAccessException)
            {
                issue = Issue(PrecheckIssueCode.TargetFolderNotWritable, $"Không có quyền ghi file Excel (file chỉ đọc?): {path}");
                return null;
            }

            return (path, false);
        }

        if (!FolderCanExist(Path.GetDirectoryName(path)))
        {
            issue = Issue(PrecheckIssueCode.TargetFolderNotWritable, $"Không tạo được thư mục cho file Excel: {Path.GetDirectoryName(path)}");
            return null;
        }

        var template = settings.TemplateFilePath?.Trim();
        if (string.IsNullOrEmpty(template) || !File.Exists(template))
        {
            issue = Issue(
                PrecheckIssueCode.TemplateNotFound,
                $"Chưa có file Excel của tháng này và không tìm thấy file template{(string.IsNullOrEmpty(template) ? "" : $": {template}")}");
            return null;
        }

        return (template, true);
    }

    private static bool FolderCanExist(string? folder)
    {
        for (var current = folder; !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
        {
            if (Directory.Exists(current))
            {
                return true;
            }

            if (File.Exists(current))
            {
                return false;
            }
        }

        return false;
    }

    // 🔵 Intent: Read through a shared read-only stream so neither Excel nor the lock probe is disturbed.
    //    🟡 Any failure to parse the package is an expected "unreadable file" issue, not a crash.
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "ClosedXML/OpenXML throw many exception types for a corrupt package.")]
    private XLWorkbook? TryOpen(string path, out PrecheckIssue? issue)
    {
        issue = null;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return new XLWorkbook(stream);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogOpenFailed(logger, ex);
            issue = Issue(PrecheckIssueCode.ExcelFileUnreadable, $"Không đọc được file Excel (file hỏng hoặc không phải .xlsx): {path}");
            return null;
        }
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

    private ExcelPrecheckResult Fail(PrecheckIssueCode code, string message) => Fail(Issue(code, message));

    private ExcelPrecheckResult Fail(PrecheckIssue issue)
    {
        LogIssue(logger, issue.Code, issue.CellAddress);
        return new ExcelPrecheckResult(null, [issue]);
    }

    private static PrecheckIssue Issue(PrecheckIssueCode code, string message) => new(IssueTarget.Excel, code, message);

    [LoggerMessage(Level = LogLevel.Information, Message = "Excel pre-check issue {Code} at {CellAddress}")]
    private static partial void LogIssue(ILogger logger, PrecheckIssueCode code, string? cellAddress);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not open the Excel workbook")]
    private static partial void LogOpenFailed(ILogger logger, Exception exception);
}
