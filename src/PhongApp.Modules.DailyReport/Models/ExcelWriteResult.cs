namespace PhongApp.Modules.DailyReport.Models;

public sealed record ExcelWriteResult(bool Success, string? BackupPath, IReadOnlyList<PrecheckIssue> Issues);
