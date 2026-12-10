using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using PhongApp.Core.Settings;
using PhongApp.Core.Time;
using PhongApp.Modules.DailyReport.Excel;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Submit;

/// <summary>
/// Never writes half by accident: both targets are pre-checked, then Excel is written, then the Sheet (PRD F9).
/// Unexpected exceptions from either writer become issues; the caller's cancellation before any write propagates.
/// </summary>
[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Writer failures are turned into issues so the popup keeps the report and offers retry/copy.")]
public sealed partial class DailyReportSubmitter(
    IDailyReportSettingsAccessor settings,
    IReportFormatter formatter,
    IExcelTimesheetWriter excel,
    IGoogleSheetWriter sheet,
    IStateStore state,
    IClock clock,
    ILogger<DailyReportSubmitter> logger) : IDailyReportSubmitter
{
    // 🔵 Intent: Strict both-OK (Q2): settings snapshot and texts first, pre-checks in parallel, issues listed
    //    Sheet first then Excel; writes only when both pre-checks passed, Excel before the Sheet.
    public async Task<SubmitResult> SubmitAsync(DailyReportData report, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(report);
        var s = settings.Load();
        if (!TryFormat(report, s, out var texts, out var templateIssue))
        {
            return Finish(Result(SubmitOutcome.PrecheckFailed, TargetStatus.NotAttempted, TargetStatus.NotAttempted, [templateIssue], texts.Clipboard, SubmitTargets.Both), report);
        }

        if (texts.Sheet.Length == 0)
        {
            return await SubmitExcelOnlyNeededAsync(report, s, texts.Clipboard, ct);
        }

        var excelPrecheck = Task.Run(() => PrecheckExcel(report, s.Excel), ct);
        var sheetPrecheck = PrecheckSheetAsync(report.Date, s.Sheet, ct);
        await Task.WhenAll(excelPrecheck, sheetPrecheck);
        var (plan, excelIssues) = await excelPrecheck;
        var (target, sheetIssues) = await sheetPrecheck;

        if (plan is null || target is null || excelIssues.Count > 0 || sheetIssues.Count > 0)
        {
            return Finish(Result(
                SubmitOutcome.PrecheckFailed, TargetStatus.NotAttempted, TargetStatus.NotAttempted, [.. sheetIssues, .. excelIssues], texts.Clipboard, SubmitTargets.Both), report);
        }

        var excelWrite = await Task.Run(() => WriteExcel(plan, s.Excel), CancellationToken.None);
        if (!excelWrite.Success)
        {
            return Finish(Result(SubmitOutcome.WriteFailed, TargetStatus.Failed, TargetStatus.NotAttempted, excelWrite.Issues, texts.Clipboard, SubmitTargets.Both), report);
        }

        var sheetWrite = await WriteSheetAsync(target, texts.Sheet, ct);
        return Finish(sheetWrite.Success
            ? Result(SubmitOutcome.Success, TargetStatus.Written, TargetStatus.Written, [], texts.Clipboard, SubmitTargets.None)
            : Result(SubmitOutcome.PartiallyWritten, TargetStatus.Written, TargetStatus.Failed, sheetWrite.Issues, texts.Clipboard, SubmitTargets.Sheet), report);
    }

    // 🔵 Intent: After Excel was written (partial write or Excel-only), only the Sheet is pre-checked and written;
    //    Excel is never touched again. 🟡 Nothing written yet → a full submit; nothing remaining → unchanged.
    public async Task<SubmitResult> RetryFailedAsync(SubmitResult previous, DailyReportData report, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(report);
        if (previous.RemainingTargets == SubmitTargets.None)
        {
            return previous;
        }

        if (previous.RemainingTargets != SubmitTargets.Sheet)
        {
            return await SubmitAsync(report, ct);
        }

        var s = settings.Load();
        if (!TryFormat(report, s, out var texts, out var templateIssue))
        {
            return Finish(Partial([templateIssue], texts.Clipboard, previous.Excel), report);
        }

        if (texts.Sheet.Length == 0)
        {
            return Finish(Result(SubmitOutcome.Success, previous.Excel, TargetStatus.Skipped, [], texts.Clipboard, SubmitTargets.None), report);
        }

        var (target, issues) = await PrecheckSheetAsync(report.Date, s.Sheet, ct);
        if (target is null || issues.Count > 0)
        {
            return Finish(Partial(issues, texts.Clipboard, previous.Excel), report);
        }

        var sheetWrite = await WriteSheetAsync(target, texts.Sheet, ct);
        return Finish(sheetWrite.Success
            ? Result(SubmitOutcome.Success, previous.Excel, TargetStatus.Written, [], texts.Clipboard, SubmitTargets.None)
            : Partial(sheetWrite.Issues, texts.Clipboard, previous.Excel), report);
    }

    // 🔵 Intent: Q2 — explicit user choice when Google is unavailable: Excel only, the Sheet stays to retry.
    //    🟡 Not a full success, so today's reminder is not suppressed.
    public async Task<SubmitResult> SubmitExcelOnlyAsync(DailyReportData report, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(report);
        var s = settings.Load();
        TryFormat(report, s, out var texts, out _);

        var (plan, issues) = await Task.Run(() => PrecheckExcel(report, s.Excel), ct);
        if (plan is null || issues.Count > 0)
        {
            return Finish(Result(SubmitOutcome.PrecheckFailed, TargetStatus.NotAttempted, TargetStatus.NotAttempted, issues, texts.Clipboard, SubmitTargets.Both), report);
        }

        var excelWrite = await Task.Run(() => WriteExcel(plan, s.Excel), CancellationToken.None);
        return Finish(excelWrite.Success
            ? Result(SubmitOutcome.PartiallyWritten, TargetStatus.Written, TargetStatus.NotAttempted, [], texts.Clipboard, SubmitTargets.Sheet)
            : Result(SubmitOutcome.WriteFailed, TargetStatus.Failed, TargetStatus.NotAttempted, excelWrite.Issues, texts.Clipboard, SubmitTargets.Both), report);
    }

    // 🔵 Intent: Leave only (old app): no work line, so the Sheet is skipped quietly; only the Excel Note is written,
    //    and a written Excel is a full success (today's reminder is suppressed).
    private async Task<SubmitResult> SubmitExcelOnlyNeededAsync(DailyReportData report, DailyReportSettings s, string clipboard, CancellationToken ct)
    {
        var (plan, issues) = await Task.Run(() => PrecheckExcel(report, s.Excel), ct);
        if (plan is null || issues.Count > 0)
        {
            return Finish(Result(SubmitOutcome.PrecheckFailed, TargetStatus.NotAttempted, TargetStatus.Skipped, issues, clipboard, SubmitTargets.Excel), report);
        }

        var excelWrite = await Task.Run(() => WriteExcel(plan, s.Excel), CancellationToken.None);
        return Finish(excelWrite.Success
            ? Result(SubmitOutcome.Success, TargetStatus.Written, TargetStatus.Skipped, [], clipboard, SubmitTargets.None)
            : Result(SubmitOutcome.WriteFailed, TargetStatus.Failed, TargetStatus.Skipped, excelWrite.Issues, clipboard, SubmitTargets.Excel), report);
    }

    // 🟡 Intent: The validator should prevent a template without placeholders; if one slips through, nothing is
    //    written and the clipboard still holds the ticket/hours lines.
    private bool TryFormat(DailyReportData report, DailyReportSettings s, out (string Sheet, string Clipboard) texts, out PrecheckIssue issue)
    {
        issue = null!;
        try
        {
            var sheetText = formatter.FormatSheetText(report, s);
            texts = (sheetText, formatter.FormatClipboardText(report, sheetText));
            return true;
        }
        catch (ArgumentException)
        {
            texts = ("", formatter.FormatClipboardText(report, "").TrimStart('\n'));
            issue = new PrecheckIssue(
                IssueTarget.Sheet, PrecheckIssueCode.SheetNotConfigured, "Template báo cáo không hợp lệ (thiếu {tickets} hoặc {ticket}). Hãy sửa trong Cài đặt.");
            return false;
        }
    }

    private (ExcelWritePlan? Plan, IReadOnlyList<PrecheckIssue> Issues) PrecheckExcel(DailyReportData report, ExcelSettings s)
    {
        try
        {
            var result = excel.Precheck(report, s);
            return (result.Plan, result.Issues);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogUnexpected(logger, IssueTarget.Excel, ex);
            return (null, [ExcelUnexpected("Lỗi không mong đợi khi kiểm tra file Excel. Xem log để biết chi tiết.")]);
        }
    }

    private async Task<(SheetTarget? Target, IReadOnlyList<PrecheckIssue> Issues)> PrecheckSheetAsync(DateOnly day, SheetSettings s, CancellationToken ct)
    {
        try
        {
            var result = await sheet.PrecheckAsync(day, s, ct);
            return (result.Target, result.Issues);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogUnexpected(logger, IssueTarget.Sheet, ex);
            return (null, [SheetUnexpected("Lỗi không mong đợi khi kiểm tra Google Sheet. Xem log để biết chi tiết.")]);
        }
    }

    // 🟡 Intent: The Excel write is not cancellable: once started it finishes (or rolls back) on its own.
    private ExcelWriteResult WriteExcel(ExcelWritePlan plan, ExcelSettings s)
    {
        try
        {
            return excel.Write(plan, s);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogUnexpected(logger, IssueTarget.Excel, ex);
            return new ExcelWriteResult(false, null, [ExcelUnexpected("Lỗi không mong đợi khi ghi file Excel. Xem log để biết chi tiết.")]);
        }
    }

    // 🟡 Intent: Excel is already written here, so even a cancellation becomes "Sheet failed" (retry later)
    //    instead of an exception that would hide the partial write from the user.
    private async Task<SheetWriteResult> WriteSheetAsync(SheetTarget target, string text, CancellationToken ct)
    {
        try
        {
            return await sheet.WriteAsync(target, text, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return new SheetWriteResult(false, [SheetUnexpected("Đã huỷ ghi Google Sheet. Hãy bấm Thử lại phần Sheet.")]);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogUnexpected(logger, IssueTarget.Sheet, ex);
            return new SheetWriteResult(false, [SheetUnexpected("Lỗi không mong đợi khi ghi Google Sheet. Xem log để biết chi tiết.")]);
        }
    }

    // 🔵 Intent: Q4 — a fully successful submit for today suppresses today's reminder; a failure to save that
    //    state must not turn a successful submit into an error.
    private SubmitResult Finish(SubmitResult result, DailyReportData report)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            var codes = string.Join(",", result.Issues.Select(i => i.Code));
            LogOutcome(logger, result.Outcome, result.Excel, result.Sheet, codes);
        }

        if (result.Outcome == SubmitOutcome.Success && report.Date == DateOnly.FromDateTime(clock.Now))
        {
            try
            {
                state.Save(state.Current with { LastReminderShownDate = report.Date });
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                LogStateNotSaved(logger, ex);
            }
        }

        return result;
    }

    private static SubmitResult Partial(IReadOnlyList<PrecheckIssue> issues, string clipboard, TargetStatus excelStatus) =>
        Result(SubmitOutcome.PartiallyWritten, excelStatus, TargetStatus.Failed, issues, clipboard, SubmitTargets.Sheet);

    private static SubmitResult Result(
        SubmitOutcome outcome, TargetStatus excelStatus, TargetStatus sheetStatus, IReadOnlyList<PrecheckIssue> issues, string clipboard, SubmitTargets remaining) =>
        new(outcome, excelStatus, sheetStatus, issues, clipboard) { RemainingTargets = remaining };

    private static PrecheckIssue ExcelUnexpected(string message) => new(IssueTarget.Excel, PrecheckIssueCode.ExcelUnexpectedError, message);

    private static PrecheckIssue SheetUnexpected(string message) => new(IssueTarget.Sheet, PrecheckIssueCode.SheetUnexpectedError, message);

    [LoggerMessage(Level = LogLevel.Information, Message = "Daily report submit: {Outcome} (Excel {Excel}, Sheet {Sheet}) issues [{Codes}]")]
    private static partial void LogOutcome(ILogger logger, SubmitOutcome outcome, TargetStatus excel, TargetStatus sheet, string codes);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error from the {Target} writer")]
    private static partial void LogUnexpected(ILogger logger, IssueTarget target, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not save the reminder state after a successful submit")]
    private static partial void LogStateNotSaved(ILogger logger, Exception exception);
}
