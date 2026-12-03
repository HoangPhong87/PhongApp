namespace PhongApp.Modules.DailyReport.Models;

/// <summary>Read-only Google Sheet pre-check: the target cell, or the issues that block writing.</summary>
public sealed record SheetPrecheckResult(SheetTarget? Target, IReadOnlyList<PrecheckIssue> Issues)
{
    public bool IsOk => Target is not null && Issues.Count == 0;
}
