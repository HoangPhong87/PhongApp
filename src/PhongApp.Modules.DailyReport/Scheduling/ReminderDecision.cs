namespace PhongApp.Modules.DailyReport.Scheduling;

/// <summary>Outcome of evaluating whether the reminder popup should appear now.</summary>
public enum ReminderDecision
{
    /// <summary>Inside the window on a workday and not yet shown today.</summary>
    Show,

    /// <summary>Before today's reminder time.</summary>
    NotDue,

    /// <summary>More than <see cref="ReminderPolicy.MissedThresholdMinutes"/> minutes after the reminder time.</summary>
    Missed,

    /// <summary>Already shown (or reported) today.</summary>
    AlreadyShownToday,

    /// <summary>Weekend or holiday.</summary>
    NotWorkday,
}
