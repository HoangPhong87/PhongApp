namespace PhongApp.Modules.DailyReport.Models;

/// <summary>Leave chosen in the popup; written only to the Excel Note row.</summary>
public enum LeaveKind
{
    None,

    /// <summary>AM休.</summary>
    Am,

    /// <summary>PM休.</summary>
    Pm,

    /// <summary>N時間休み, or 休み (whole day) without hours.</summary>
    Hours,

    /// <summary>用事.</summary>
    Errand,
}
