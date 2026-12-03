namespace PhongApp.Modules.DailyReport.Models;

/// <summary>Outcome of a submit, with the text the user can copy if something was not written.</summary>
public sealed record SubmitResult(
    SubmitOutcome Outcome,
    TargetStatus Excel,
    TargetStatus Sheet,
    IReadOnlyList<PrecheckIssue> Issues,
    string ClipboardText)
{
    /// <summary>Targets still to write (drives "Thử lại phần Sheet").</summary>
    public SubmitTargets RemainingTargets { get; init; }
}
