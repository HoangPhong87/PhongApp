using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.Submit;

/// <summary>Writes a daily report to Excel and the Google Sheet (implemented in task 024).</summary>
public interface IDailyReportSubmitter
{
    /// <summary>Pre-checks both targets, then writes Excel and the Sheet only if both are OK.</summary>
    Task<SubmitResult> SubmitAsync(DailyReportData report, CancellationToken ct);

    /// <summary>After <see cref="SubmitOutcome.PartiallyWritten"/>, writes only the Sheet again.</summary>
    Task<SubmitResult> RetryFailedAsync(SubmitResult previous, DailyReportData report, CancellationToken ct);

    /// <summary>Pre-checks and writes only the Excel timesheet (user-confirmed, decision Q2).</summary>
    Task<SubmitResult> SubmitExcelOnlyAsync(DailyReportData report, CancellationToken ct);
}
