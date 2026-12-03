namespace PhongApp.Modules.DailyReport.Models;

public sealed record SheetWriteResult(bool Success, IReadOnlyList<PrecheckIssue> Issues);
