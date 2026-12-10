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

    // 🔵 Intent: Apply a pre-check plan without ever leaving a half-written file: everything is built in memory,
    //    saved to a temp file in the target folder, then swapped in (File.Replace) or moved (new month file).
    //    🟡 The plan is re-verified against the file first, and the backup is taken just before the swap, so a
    //    failure at any earlier step leaves the original file and the backup folder untouched.
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Last-chance guard: any failure becomes an ExcelUnexpectedError result and the original file is kept.")]
    public ExcelWriteResult Write(ExcelWritePlan plan, ExcelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(settings);

        var tempPath = TempPathFor(plan.FilePath);
        try
        {
            if (CheckTarget(plan) is { } targetIssue)
            {
                return WriteFail([targetIssue]);
            }

            using var workbook = TryOpen(plan.CreateFromTemplate ? plan.TemplatePath! : plan.FilePath, out var openIssue);
            if (workbook is null)
            {
                return WriteFail([openIssue!]);
            }

            var layoutResult = TimesheetLayoutReader.Read(workbook, settings);
            if (layoutResult.Layout is not { } layout)
            {
                return WriteFail([layoutResult.Issue!]);
            }

            var sheet = workbook.Worksheet(layout.WorksheetName);
            var verifyIssues = Reverify(plan, sheet, layout);
            if (verifyIssues.Count > 0)
            {
                return WriteFail(verifyIssues);
            }

            ApplyPlan(plan, settings, workbook, sheet, layout);
            if (plan.CreateFromTemplate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(plan.FilePath)!);
            }

            workbook.SaveAs(tempPath);
            return plan.CreateFromTemplate ? PublishNewFile(tempPath, plan.FilePath) : ReplaceExistingFile(tempPath, plan.FilePath);
        }
        catch (UnauthorizedAccessException)
        {
            return WriteFail([Issue(PrecheckIssueCode.TargetFolderNotWritable, $"Không có quyền ghi vào thư mục của file Excel: {Path.GetDirectoryName(plan.FilePath)}")]);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogWriteFailed(logger, ex);
            return WriteFail([Issue(PrecheckIssueCode.ExcelUnexpectedError, "Lỗi không mong đợi khi ghi file Excel. File gốc không bị thay đổi.")]);
        }
        finally
        {
            TryDelete(tempPath);
        }
    }

    // 🔵 Intent: The situation on disk must still match the plan: an existing file still exists and is not open in
    //    Excel; a new month file has not been created by someone else in the meantime.
    private static PrecheckIssue? CheckTarget(ExcelWritePlan plan)
    {
        if (plan.CreateFromTemplate)
        {
            return File.Exists(plan.FilePath) ? Changed($"File Excel của tháng vừa được tạo trong lúc ghi: {plan.FilePath}") : null;
        }

        if (!File.Exists(plan.FilePath))
        {
            return Changed($"Không còn thấy file Excel: {plan.FilePath}");
        }

        return FileLockProbe.IsLocked(plan.FilePath) ? LockedIssue() : null;
    }

    // 🟡 Intent: Rows may have been added, moved or filled since the pre-check (the user edits the file by hand).
    //    Writing by row number would then hit the wrong ticket, so any mismatch aborts; a filled cell is reported
    //    exactly like in the pre-check.
    private static List<PrecheckIssue> Reverify(ExcelWritePlan plan, IXLWorksheet sheet, TimesheetLayout layout)
    {
        var moved = layout.DayColumn(plan.Date.Day) != plan.DayColumn
            || plan.NewRows.Any(e => layout.TaskRowsByKey.ContainsKey(TicketNormalizer.ToMatchKey(e.Ticket)))
            || plan.ExistingRowWrites.Any(w =>
                !layout.TaskRowsByKey.TryGetValue(TicketNormalizer.ToMatchKey(w.Ticket), out var row) || row != w.Row);
        if (moved || (plan.NoteWrite is { } note && layout.NoteRow != note.Row))
        {
            return [Changed("Các dòng ticket trong file Excel đã thay đổi sau khi kiểm tra.")];
        }

        var issues = plan.ExistingRowWrites
            .Select(w => TimesheetCellCheck.NotEmptyIssue(sheet.Cell(w.Row, plan.DayColumn), w.Ticket, plan.Date.Day))
            .OfType<PrecheckIssue>()
            .ToList();
        if (plan.NoteWrite is { } noteWrite
            && NoteIssue(sheet.Cell(noteWrite.Row, plan.DayColumn), noteWrite.Text, plan.Date.Day, out _) is { } noteIssue)
        {
            issues.Add(noteIssue);
        }

        return issues;
    }

    // 🔵 Intent: Year/month only for a new file; hours as a fraction of a day in h:mm; the leave note goes into the
    //    Note row before any row is inserted (insertion pushes it down with its contents); new tickets get rows above
    //    the total row, then their hours. Excel recalculates every formula when the file is opened.
    private void ApplyPlan(ExcelWritePlan plan, ExcelSettings settings, XLWorkbook workbook, IXLWorksheet sheet, TimesheetLayout layout)
    {
        if (plan.CreateFromTemplate)
        {
            sheet.Cell(settings.YearCell.Trim()).Value = plan.Date.Year;
            sheet.Cell(settings.MonthCell.Trim()).Value = plan.Date.Month;
        }

        if (plan.NoteWrite is { } note)
        {
            sheet.Cell(note.Row, plan.DayColumn).Value = note.Text;
        }

        foreach (var write in plan.ExistingRowWrites)
        {
            SetHours(sheet.Cell(write.Row, plan.DayColumn), write.Hours);
        }

        var inserted = TimesheetRowInserter.InsertTicketRows(sheet, layout, plan.NewRows, settings);
        for (var i = 0; i < inserted.NewRowNumbers.Count; i++)
        {
            SetHours(sheet.Cell(inserted.NewRowNumbers[i], plan.DayColumn), plan.NewRows[i].Hours);
        }

        foreach (var address in inserted.Warnings)
        {
            LogFormulaNotExtended(logger, address);
        }

        workbook.FullCalculationOnLoad = true;
    }

    private static void SetHours(IXLCell cell, decimal hours)
    {
        cell.Value = (double)hours / 24.0;
        cell.Style.NumberFormat.Format = "h:mm";
    }

    // 🔵 Intent: File.Move without overwrite: if the month file appeared meanwhile, it is never replaced.
    private ExcelWriteResult PublishNewFile(string tempPath, string path)
    {
        try
        {
            File.Move(tempPath, path, overwrite: false);
        }
        catch (IOException) when (File.Exists(path))
        {
            return WriteFail([Changed($"File Excel của tháng vừa được tạo trong lúc ghi: {path}")]);
        }

        LogWritten(logger, true);
        return new ExcelWriteResult(true, null, []);
    }

    // 🔵 Intent: Probe the lock again right before the swap (Excel may have opened the file while we were saving),
    //    back up, then File.Replace — an atomic swap on NTFS. A sharing violation at the swap is still "file open".
    private ExcelWriteResult ReplaceExistingFile(string tempPath, string path)
    {
        if (FileLockProbe.IsLocked(path))
        {
            return WriteFail([LockedIssue()]);
        }

        var backupPath = _backup.Backup(path);
        try
        {
            File.Replace(tempPath, path, null);
        }
        catch (IOException) when (FileLockProbe.IsLocked(path))
        {
            return WriteFail([LockedIssue()]);
        }

        LogWritten(logger, false);
        return new ExcelWriteResult(true, backupPath, []);
    }

    private static string TempPathFor(string path) => Path.Combine(
        Path.GetDirectoryName(path) ?? "",
        $"{Path.GetFileNameWithoutExtension(path)}.phongapp-{Guid.NewGuid():N}.tmp.xlsx");

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Best-effort cleanup of our own temp file.")]
    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogTempNotDeleted(logger, ex);
        }
    }

    private static PrecheckIssue LockedIssue() =>
        Issue(PrecheckIssueCode.ExcelFileLocked, "File Excel đang mở. Hãy đóng file Excel rồi bấm Thử lại.");

    private static PrecheckIssue Changed(string detail) =>
        Issue(PrecheckIssueCode.ExcelUnexpectedError, $"{detail} Không ghi gì vào file Excel; hãy bấm Thử lại.");

    private ExcelWriteResult WriteFail(IReadOnlyList<PrecheckIssue> issues)
    {
        foreach (var issue in issues)
        {
            LogIssue(logger, issue.Code, issue.CellAddress);
        }

        return new ExcelWriteResult(false, null, issues);
    }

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
            var ticket = ReportFormatter.ExcelLabel(entry);
            if (!layout.TaskRowsByKey.TryGetValue(TicketNormalizer.ToMatchKey(ticket), out var row))
            {
                newRows.Add(entry with { Ticket = ticket });
                continue;
            }

            var cell = sheet.Cell(row, column);
            if (TimesheetCellCheck.NotEmptyIssue(cell, ticket, day) is { } notEmpty)
            {
                issues.Add(notEmpty);
                continue;
            }

            writes.Add(new ExcelCellWrite(row, cell.Address.ToStringRelative(), ticket, entry.Hours));
        }

        var noteWrite = PlanNote(report, sheet, layout, column, issues);
        foreach (var issue in issues)
        {
            LogIssue(logger, issue.Code, issue.CellAddress);
        }

        if (issues.Count > 0)
        {
            return new ExcelPrecheckResult(null, issues);
        }

        var plan = new ExcelWritePlan(
            path, source.FromTemplate, source.FromTemplate ? source.Path : null, report.Date, column, writes, newRows, noteWrite);
        return new ExcelPrecheckResult(plan, []);
    }

    // 🔵 Intent: The leave note goes only into the Note row (old app). Never overwrite: other text there is an issue,
    //    the same text means nothing to write. A missing Note row matters only when there is a leave to write.
    private static ExcelNoteWrite? PlanNote(DailyReportData report, IXLWorksheet sheet, TimesheetLayout layout, int column, List<PrecheckIssue> issues)
    {
        var note = report.LeaveNote.Trim();
        if (note.Length == 0)
        {
            return null;
        }

        if (layout.NoteRow is not { } noteRow)
        {
            issues.Add(Issue(PrecheckIssueCode.NoteRowNotFound, "File Excel không có dòng 'Note' dưới dòng 'Tổng thời gian' để ghi ngày nghỉ"));
            return null;
        }

        var cell = sheet.Cell(noteRow, column);
        if (NoteIssue(cell, note, report.Date.Day, out var sameText) is { } issue)
        {
            issues.Add(issue);
            return null;
        }

        return sameText ? null : new ExcelNoteWrite(noteRow, cell.Address.ToStringRelative(), note);
    }

    private static PrecheckIssue? NoteIssue(IXLCell cell, string note, int day, out bool sameText)
    {
        var existing = cell.HasFormula ? null : cell.GetString().Trim();
        sameText = existing == note;
        if (sameText || (existing is { Length: 0 } && !cell.HasFormula))
        {
            return null;
        }

        var address = cell.Address.ToStringRelative();
        var shown = existing is null ? "công thức" : $"\"{existing}\"";
        return new PrecheckIssue(
            IssueTarget.Excel,
            PrecheckIssueCode.ExcelNoteNotEmpty,
            string.Create(CultureInfo.InvariantCulture, $"Ô {address} — Note ngày {day:00} — đã có {shown}"),
            address);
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
    //    🟡 The bytes are copied to memory: ClosedXML re-reads its source stream on SaveAs, and the file handle
    //    must be closed before the file is replaced. A parse failure is an "unreadable file" issue, not a crash.
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "ClosedXML/OpenXML throw many exception types for a corrupt package.")]
    private XLWorkbook? TryOpen(string path, out PrecheckIssue? issue)
    {
        issue = null;
        try
        {
            var buffer = new MemoryStream();
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                stream.CopyTo(buffer);
            }

            buffer.Position = 0;
            return new XLWorkbook(buffer);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogOpenFailed(logger, ex);
            issue = Issue(PrecheckIssueCode.ExcelFileUnreadable, $"Không đọc được file Excel (file hỏng hoặc không phải .xlsx): {path}");
            return null;
        }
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

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error while writing the Excel timesheet; the original file was kept")]
    private static partial void LogWriteFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Total-row formula at {CellAddress} is not a simple SUM and was left unchanged")]
    private static partial void LogFormulaNotExtended(ILogger logger, string cellAddress);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not delete the temporary Excel file")]
    private static partial void LogTempNotDeleted(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Excel timesheet written (new file from template: {CreatedFromTemplate})")]
    private static partial void LogWritten(ILogger logger, bool createdFromTemplate);
}
