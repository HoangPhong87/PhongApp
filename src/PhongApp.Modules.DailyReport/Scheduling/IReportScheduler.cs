namespace PhongApp.Modules.DailyReport.Scheduling;

/// <summary>Raises the daily reminder at most once per workday (PRD F5).</summary>
public interface IReportScheduler
{
    /// <summary>
    /// Raised with the report day when the popup should appear. Raised on the thread that ran the check
    /// (a thread-pool thread for timer ticks); handlers must marshal to the UI thread themselves.
    /// </summary>
    event EventHandler<DateOnly>? ReminderDue;

    /// <summary>Checks immediately, then every 10 seconds; also re-checks on resume and settings changes.</summary>
    void Start();

    /// <summary>Stops the timer and unsubscribes from resume / settings events.</summary>
    void Shutdown();

    /// <summary>Evaluates the reminder rule once, right now.</summary>
    void CheckNow();
}
