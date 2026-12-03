using NSubstitute;
using PhongApp.Core.Settings;
using PhongApp.Core.Time;

namespace PhongApp.Core.Tests.Time;

public sealed class WorkdayCalendarTests
{
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();

    public WorkdayCalendarTests() => _settings.Current.Returns(new AppSettings());

    [Theory]
    [InlineData(2026, 11, 30)] // Monday
    [InlineData(2026, 12, 1)] // Tuesday
    [InlineData(2026, 12, 2)] // Wednesday
    [InlineData(2026, 12, 3)] // Thursday
    [InlineData(2026, 12, 4)] // Friday
    public void IsWorkday_WeekdayWithoutHoliday_ReturnsTrue(int year, int month, int day)
    {
        var calendar = new WorkdayCalendar(_settings);

        Assert.True(calendar.IsWorkday(new DateOnly(year, month, day)));
    }

    [Theory]
    [InlineData(2026, 12, 5)] // Saturday
    [InlineData(2026, 12, 6)] // Sunday
    public void IsWorkday_Weekend_ReturnsFalse(int year, int month, int day)
    {
        var calendar = new WorkdayCalendar(_settings);

        Assert.False(calendar.IsWorkday(new DateOnly(year, month, day)));
    }

    [Fact]
    public void IsWorkday_WeekdayListedAsHoliday_ReturnsFalse()
    {
        _settings.Current.Returns(WithHolidays(new DateOnly(2026, 12, 31)));
        var calendar = new WorkdayCalendar(_settings);

        Assert.False(calendar.IsWorkday(new DateOnly(2026, 12, 31)));
        Assert.True(calendar.IsWorkday(new DateOnly(2026, 12, 30)));
    }

    [Fact]
    public void IsWorkday_HolidaysChangedAfterConstruction_UsesLatestSettings()
    {
        var calendar = new WorkdayCalendar(_settings);
        var date = new DateOnly(2026, 12, 31);
        Assert.True(calendar.IsWorkday(date));

        _settings.Current.Returns(WithHolidays(date));
        Assert.False(calendar.IsWorkday(date));

        _settings.Current.Returns(new AppSettings());
        Assert.True(calendar.IsWorkday(date));
    }

    [Fact]
    public void SystemClock_Now_IsCloseToLocalTime()
    {
        var before = DateTime.Now;
        var now = new SystemClock().Now;
        var after = DateTime.Now;

        Assert.InRange(now, before, after);
        Assert.Equal(DateTimeKind.Local, now.Kind);
    }

    private static AppSettings WithHolidays(params DateOnly[] holidays) =>
        new() { General = new GeneralSettings { Holidays = holidays } };
}
