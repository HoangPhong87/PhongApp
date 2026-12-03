namespace PhongApp.Modules.DailyReport.Models;

public enum SubmitOutcome
{
    /// <summary>Everything requested was written.</summary>
    Success,

    /// <summary>A pre-check failed; nothing was written.</summary>
    PrecheckFailed,

    /// <summary>The Excel write failed; the Sheet was not attempted.</summary>
    WriteFailed,

    /// <summary>Excel was written but the Sheet write failed.</summary>
    PartiallyWritten,
}
