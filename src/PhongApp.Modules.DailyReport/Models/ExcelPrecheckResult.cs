namespace PhongApp.Modules.DailyReport.Models;

/// <summary>Read-only Excel pre-check: the write plan, or the issues that block writing.</summary>
public sealed record ExcelPrecheckResult(ExcelWritePlan? Plan, IReadOnlyList<PrecheckIssue> Issues)
{
    public bool IsOk => Plan is not null && Issues.Count == 0;
}
