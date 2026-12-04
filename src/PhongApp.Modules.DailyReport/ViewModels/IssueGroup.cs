namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Issues of one target in the submit result dialog, e.g. "Google Sheet" or "Excel".</summary>
public sealed record IssueGroup(string Header, IReadOnlyList<string> Lines);
