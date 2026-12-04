using System.Diagnostics.CodeAnalysis;
using System.IO;
using Microsoft.Extensions.Logging;
using PhongApp.Core.Platform;
using PhongApp.Core.Settings;
using PhongApp.Core.Time;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Scheduling;

/// <summary>Timer-based <see cref="IReportScheduler"/> persisting the shown day in state.json.</summary>
public sealed partial class ReportScheduler(
    IClock clock,
    IWorkdayCalendar calendar,
    IStateStore state,
    IDailyReportSettingsAccessor settings,
    IPowerEvents power,
    ILogger<ReportScheduler> logger) : IReportScheduler, IDisposable
{
    private static readonly TimeSpan _tickPeriod = TimeSpan.FromSeconds(10);

    private readonly Lock _gate = new();
    private Timer? _timer;
    private DateOnly? _lastRaisedDay;

    public event EventHandler<DateOnly>? ReminderDue;

    // 🔵 Intent: Subscribe to resume / settings changes, check once at startup, then tick every 10 s (task 011).
    public void Start()
    {
        lock (_gate)
        {
            if (_timer is not null)
            {
                return;
            }

            power.Resumed += OnTrigger;
            settings.Changed += OnTrigger;
            _timer = new Timer(OnTick, null, _tickPeriod, _tickPeriod);
        }

        CheckNow();
    }

    // 🔵 Intent: Undo everything Start did; safe to call more than once.
    public void Shutdown()
    {
        Timer? timer;
        lock (_gate)
        {
            timer = _timer;
            if (timer is null)
            {
                return;
            }

            _timer = null;
            power.Resumed -= OnTrigger;
            settings.Changed -= OnTrigger;
        }

        timer.Dispose();
    }

    // 🔵 Intent: Decide and persist under the lock, so overlapping triggers cannot show two popups; the state is
    //    saved before the event so a crashing handler does not cause a second popup. 🟡 The event is raised outside
    //    the lock on the calling thread; the launcher (013) marshals to the UI thread.
    public void CheckNow()
    {
        DateOnly today;
        lock (_gate)
        {
            var now = clock.Now;
            today = DateOnly.FromDateTime(now);
            var decision = ReminderPolicy.Evaluate(now, settings.Load().ReminderTime, LastShownDay(), calendar.IsWorkday(today));
            if (decision != ReminderDecision.Show)
            {
                return;
            }

            _lastRaisedDay = today;
            SaveShownDay(today);
        }

        LogReminderDue(logger, today);
        ReminderDue?.Invoke(this, today);
    }

    public void Dispose() => Shutdown();

    // 🟡 Intent: The in-memory day guards against a second popup when state.json could not be written.
    private DateOnly? LastShownDay()
    {
        var saved = state.Current.LastReminderShownDate;
        return _lastRaisedDay is { } raised && (saved is null || raised > saved) ? raised : saved;
    }

    private void SaveShownDay(DateOnly day)
    {
        try
        {
            state.Save(state.Current with { LastReminderShownDate = day });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogStateSaveFailed(logger, ex);
        }
    }

    private void OnTrigger(object? sender, EventArgs e) => SafeCheck();

    private void OnTick(object? timerState) => SafeCheck();

    // 🟡 Intent: Timer / event callbacks must never crash the process; failures are logged and retried next tick.
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Last-chance handler for timer and system event callbacks.")]
    private void SafeCheck()
    {
        try
        {
            CheckNow();
        }
        catch (Exception ex)
        {
            LogCheckFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Daily report reminder due for {Day}")]
    private static partial void LogReminderDue(ILogger logger, DateOnly day);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not save the reminder state; using the in-memory value")]
    private static partial void LogStateSaveFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Reminder check failed")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);
}
