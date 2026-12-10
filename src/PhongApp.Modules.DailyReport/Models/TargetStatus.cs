namespace PhongApp.Modules.DailyReport.Models;

public enum TargetStatus
{
    NotAttempted,
    Written,
    Failed,

    /// <summary>Nothing to write there (leave only: no work line for the Sheet).</summary>
    Skipped,
}
