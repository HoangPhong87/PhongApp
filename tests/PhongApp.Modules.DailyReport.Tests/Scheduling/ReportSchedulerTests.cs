using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PhongApp.Core.Platform;
using PhongApp.Core.Settings;
using PhongApp.Core.Time;
using PhongApp.Modules.DailyReport.Scheduling;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Tests.Scheduling;

public sealed class ReportSchedulerTests : IDisposable
{
    private static readonly DateOnly _dec03 = new(2026, 12, 3);

    private readonly IClock _clock = Substitute.For<IClock>();
    private readonly IWorkdayCalendar _calendar = Substitute.For<IWorkdayCalendar>();
    private readonly IStateStore _state = Substitute.For<IStateStore>();
    private readonly IDailyReportSettingsAccessor _settings = Substitute.For<IDailyReportSettingsAccessor>();
    private readonly IPowerEvents _power = Substitute.For<IPowerEvents>();
    private readonly List<DateOnly> _raised = [];
    private readonly ReportScheduler _scheduler;
    private AppState _currentState = new();

    public ReportSchedulerTests()
    {
        _calendar.IsWorkday(Arg.Any<DateOnly>()).Returns(ci => ci.Arg<DateOnly>().DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday));
        _state.Current.Returns(_ => _currentState);
        _state.When(s => s.Save(Arg.Any<AppState>())).Do(ci => _currentState = ci.Arg<AppState>());
        _settings.Load().Returns(new DailyReportSettings { ReminderTime = new TimeOnly(17, 30) });
        _scheduler = new ReportScheduler(_clock, _calendar, _state, _settings, _power, NullLogger<ReportScheduler>.Instance);
        _scheduler.ReminderDue += (_, day) => _raised.Add(day);
    }

    public void Dispose() => _scheduler.Dispose();

    [Fact]
    public void CheckNow_InsideWindow_RaisesOnceAndSavesState()
    {
        SetNow(2026, 12, 3, 17, 30, 5);

        _scheduler.CheckNow();

        Assert.Equal([_dec03], _raised);
        _state.Received(1).Save(Arg.Is<AppState>(s => s.LastReminderShownDate == _dec03));
    }

    [Fact]
    public void CheckNow_Twice_RaisesOnlyOnce()
    {
        SetNow(2026, 12, 3, 17, 30, 5);

        _scheduler.CheckNow();
        _scheduler.CheckNow();

        Assert.Single(_raised);
    }

    [Fact]
    public void CheckNow_StateSaveFails_StillRaisesOnlyOnce()
    {
        SetNow(2026, 12, 3, 17, 30, 5);
        _state.When(s => s.Save(Arg.Any<AppState>())).Do(_ => throw new IOException("locked"));

        _scheduler.CheckNow();
        _scheduler.CheckNow();

        Assert.Equal([_dec03], _raised);
    }

    [Fact]
    public void CheckNow_SavesStateBeforeRaising()
    {
        SetNow(2026, 12, 3, 17, 30, 5);
        DateOnly? savedWhenRaised = null;
        _scheduler.ReminderDue += (_, _) => savedWhenRaised = _currentState.LastReminderShownDate;

        _scheduler.CheckNow();

        Assert.Equal(_dec03, savedWhenRaised);
    }

    [Fact]
    public void CheckNow_AtWindowEnd_Raises()
    {
        SetNow(2026, 12, 3, 17, 40, 0);

        _scheduler.CheckNow();

        Assert.Single(_raised);
    }

    [Fact]
    public void CheckNow_AfterWindow_MissedAndStateNotSaved()
    {
        SetNow(2026, 12, 3, 17, 40, 1);

        _scheduler.CheckNow();

        Assert.Empty(_raised);
        _state.DidNotReceive().Save(Arg.Any<AppState>());
    }

    [Fact]
    public void CheckNow_BeforeReminder_NotRaised()
    {
        SetNow(2026, 12, 3, 17, 29, 55);

        _scheduler.CheckNow();

        Assert.Empty(_raised);
    }

    [Fact]
    public void CheckNow_Saturday_NotRaised()
    {
        SetNow(2026, 12, 5, 17, 30, 5);

        _scheduler.CheckNow();

        Assert.Empty(_raised);
    }

    [Fact]
    public void CheckNow_HolidayOnWeekday_NotRaised()
    {
        SetNow(2026, 12, 3, 17, 30, 5);
        _calendar.IsWorkday(_dec03).Returns(false);

        _scheduler.CheckNow();

        Assert.Empty(_raised);
    }

    [Fact]
    public void CheckNow_AlreadyShownToday_NotRaisedButNextDayRaised()
    {
        _currentState = new AppState { LastReminderShownDate = _dec03 };
        SetNow(2026, 12, 3, 17, 30, 5);

        _scheduler.CheckNow();
        Assert.Empty(_raised);

        SetNow(2026, 12, 4, 17, 31, 0);
        _scheduler.CheckNow();
        Assert.Equal([new DateOnly(2026, 12, 4)], _raised);
    }

    [Fact]
    public void SettingsChanged_NewReminderTimeNow_RaisesWithoutTick()
    {
        SetNow(2026, 12, 3, 17, 50, 3);
        _scheduler.Start();
        Assert.Empty(_raised);

        _settings.Load().Returns(new DailyReportSettings { ReminderTime = new TimeOnly(17, 50) });
        _settings.Changed += Raise.Event();

        Assert.Equal([_dec03], _raised);
    }

    [Theory]
    [InlineData(35, 1)]
    [InlineData(45, 0)]
    public void PowerResumed_ChecksImmediately(int minute, int expectedCount)
    {
        SetNow(2026, 12, 3, 17, 20, 0);
        _scheduler.Start();

        SetNow(2026, 12, 3, 17, minute, 0);
        _power.Resumed += Raise.Event();

        Assert.Equal(expectedCount, _raised.Count);
    }

    [Fact]
    public void Start_InsideWindow_ChecksImmediately()
    {
        SetNow(2026, 12, 3, 17, 32, 0);

        _scheduler.Start();

        Assert.Single(_raised);
    }

    [Fact]
    public void Shutdown_UnsubscribesEvents()
    {
        SetNow(2026, 12, 3, 17, 20, 0);
        _scheduler.Start();
        _scheduler.Shutdown();

        SetNow(2026, 12, 3, 17, 35, 0);
        _power.Resumed += Raise.Event();
        _settings.Changed += Raise.Event();

        Assert.Empty(_raised);
    }

    [Fact]
    public void Start_Twice_SubscribesOnce()
    {
        SetNow(2026, 12, 3, 17, 20, 0);
        _scheduler.Start();
        _scheduler.Start();

        SetNow(2026, 12, 3, 17, 35, 0);
        _power.Resumed += Raise.Event();

        Assert.Single(_raised);
        _state.Received(1).Save(Arg.Any<AppState>());
    }

    [Fact]
    public void HandlerThrows_StateAlreadySaved()
    {
        using var scheduler = new ReportScheduler(_clock, _calendar, _state, _settings, _power, NullLogger<ReportScheduler>.Instance);
        scheduler.ReminderDue += (_, _) => throw new InvalidOperationException("handler");
        SetNow(2026, 12, 3, 17, 30, 5);

        Assert.Throws<InvalidOperationException>(scheduler.CheckNow);
        Assert.Equal(_dec03, _currentState.LastReminderShownDate);
    }

    [Fact]
    public void EventCallback_CheckThrows_IsSwallowed()
    {
        SetNow(2026, 12, 3, 17, 20, 0);
        _scheduler.Start();
        _settings.Load().Returns(_ => throw new InvalidOperationException("broken settings"));

        var ex = Record.Exception(() => _power.Resumed += Raise.Event());

        Assert.Null(ex);
        Assert.Empty(_raised);
    }

    [Fact]
    public void Shutdown_WithoutStart_AndTwice_DoesNotThrow()
    {
        _scheduler.Shutdown();
        _scheduler.Start();
        _scheduler.Shutdown();
        _scheduler.Shutdown();
    }

    private void SetNow(int year, int month, int day, int hour, int minute, int second) =>
        _clock.Now.Returns(new DateTime(year, month, day, hour, minute, second));
}
