namespace PhongApp.Modules.DailyReport.Scheduling;

/// <summary>Pure rule deciding whether the reminder is due (PRD F5).</summary>
public static class ReminderPolicy
{
    /// <summary>A reminder more than this many minutes late is skipped as missed.</summary>
    public const int MissedThresholdMinutes = 10;

    // 🔵 Intent: Order AlreadyShownToday → NotWorkday → NotDue → Missed → Show (task 011); window end is inclusive.
    //    🟡 The window is on the same calendar day, so a reminder after 23:50 can be cut short at midnight.
    public static ReminderDecision Evaluate(DateTime now, TimeOnly reminderTime, DateOnly? lastShownDate, bool isWorkday)
    {
        var today = DateOnly.FromDateTime(now);
        if (lastShownDate == today)
        {
            return ReminderDecision.AlreadyShownToday;
        }

        if (!isWorkday)
        {
            return ReminderDecision.NotWorkday;
        }

        var due = today.ToDateTime(reminderTime);
        if (now < due)
        {
            return ReminderDecision.NotDue;
        }

        return now > due.AddMinutes(MissedThresholdMinutes) ? ReminderDecision.Missed : ReminderDecision.Show;
    }
}
