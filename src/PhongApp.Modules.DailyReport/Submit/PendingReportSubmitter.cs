using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Submit;

/// <summary>
/// Placeholder until the real submitter (task 024): writes nothing and returns the text to copy, so the host's
/// ValidateOnBuild passes and the popup stays usable. Registered with TryAdd, so a real registration replaces it.
/// </summary>
internal sealed class PendingReportSubmitter(IReportFormatter formatter, IDailyReportSettingsAccessor settings) : IDailyReportSubmitter
{
    private const string Message = "Chức năng ghi báo cáo chưa được cài đặt trong phiên bản này. Hãy sao chép nội dung và ghi thủ công.";

    // 🔴 Intent: Not in the plan; needed because ReportPopupViewModel (registered now) depends on IDailyReportSubmitter.
    public Task<SubmitResult> SubmitAsync(DailyReportData report, CancellationToken ct) => Task.FromResult(NotWritten(report));

    public Task<SubmitResult> RetryFailedAsync(SubmitResult previous, DailyReportData report, CancellationToken ct) =>
        Task.FromResult(NotWritten(report));

    public Task<SubmitResult> SubmitExcelOnlyAsync(DailyReportData report, CancellationToken ct) => Task.FromResult(NotWritten(report));

    private SubmitResult NotWritten(DailyReportData report)
    {
        var current = settings.Load();
        var sheetText = formatter.FormatSheetText(report, current.Template, current.TicketSentenceTemplate);
        return new SubmitResult(
            SubmitOutcome.PrecheckFailed,
            TargetStatus.NotAttempted,
            TargetStatus.NotAttempted,
            [new PrecheckIssue(IssueTarget.Excel, PrecheckIssueCode.ExcelNotConfigured, Message)],
            formatter.FormatClipboardText(report, sheetText))
        {
            RemainingTargets = SubmitTargets.Both,
        };
    }
}
