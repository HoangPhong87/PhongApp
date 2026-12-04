using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.Submit;

/// <summary>When the popup may offer "Chỉ ghi Excel" (decision Q2): Google is unavailable but Excel is fine.</summary>
public static class ExcelOnlyPolicy
{
    /// <summary>Sheet issues meaning "Google cannot be reached or used right now", as opposed to a wrong Sheet layout.</summary>
    public static IReadOnlySet<PrecheckIssueCode> GoogleUnavailableCodes { get; } = new HashSet<PrecheckIssueCode>
    {
        PrecheckIssueCode.GoogleNotSignedIn,
        PrecheckIssueCode.GoogleAuthExpired,
        PrecheckIssueCode.GoogleForbidden,
        PrecheckIssueCode.GoogleNetworkError,
    };

    // 🔵 Intent: Q2 — only a failed pre-check whose every issue is a Google-unavailable Sheet issue (so the Excel
    //    pre-check passed). A layout problem (tab, date, name, filled cell) must be fixed, not bypassed.
    public static bool IsEligible(SubmitResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Outcome == SubmitOutcome.PrecheckFailed
            && result.Issues.Count > 0
            && result.Issues.All(i => i.Target == IssueTarget.Sheet && GoogleUnavailableCodes.Contains(i.Code));
    }
}
