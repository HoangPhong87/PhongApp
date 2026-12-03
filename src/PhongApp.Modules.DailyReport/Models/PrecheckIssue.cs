namespace PhongApp.Modules.DailyReport.Models;

/// <summary>An expected business problem found before or during a write; <see cref="Message"/> is Vietnamese.</summary>
public sealed record PrecheckIssue(IssueTarget Target, PrecheckIssueCode Code, string Message, string? CellAddress = null);
