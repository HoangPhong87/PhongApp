using System.Globalization;
using PhongApp.Modules.DailyReport.Scheduling;

namespace PhongApp.Modules.DailyReport.Tests.Scheduling;

public sealed class ReminderPolicyTests
{
    private static readonly TimeOnly _reminder = new(17, 30);
    private static readonly DateOnly _dec03 = new(2026, 12, 3);

    [Theory]
    [InlineData("2026-12-03 17:30:00", null, true, ReminderDecision.Show)]
    [InlineData("2026-12-03 17:30:05", null, true, ReminderDecision.Show)]
    [InlineData("2026-12-03 17:40:00", null, true, ReminderDecision.Show)]
    [InlineData("2026-12-03 17:40:01", null, true, ReminderDecision.Missed)]
    [InlineData("2026-12-03 23:00:00", null, true, ReminderDecision.Missed)]
    [InlineData("2026-12-03 17:29:55", null, true, ReminderDecision.NotDue)]
    [InlineData("2026-12-03 08:00:00", null, true, ReminderDecision.NotDue)]
    [InlineData("2026-12-03 17:30:05", null, false, ReminderDecision.NotWorkday)]
    [InlineData("2026-12-03 17:30:05", "2026-12-03", true, ReminderDecision.AlreadyShownToday)]
    [InlineData("2026-12-03 17:30:05", "2026-12-02", true, ReminderDecision.Show)]
    [InlineData("2026-12-03 17:30:05", "2026-12-03", false, ReminderDecision.AlreadyShownToday)]
    [InlineData("2026-12-03 08:00:00", "2026-12-02", false, ReminderDecision.NotWorkday)]
    [InlineData("2026-12-03 17:50:00", null, false, ReminderDecision.NotWorkday)]
    public void Evaluate_Table_ReturnsDecision(string now, string? lastShown, bool isWorkday, ReminderDecision expected)
    {
        var last = lastShown is null ? (DateOnly?)null : DateOnly.Parse(lastShown, CultureInfo.InvariantCulture);

        var decision = ReminderPolicy.Evaluate(DateTime.Parse(now, CultureInfo.InvariantCulture), _reminder, last, isWorkday);

        Assert.Equal(expected, decision);
    }

    [Fact]
    public void Evaluate_NextDayAfterShown_Shows() =>
        Assert.Equal(
            ReminderDecision.Show,
            ReminderPolicy.Evaluate(new DateTime(2026, 12, 4, 17, 31, 0), _reminder, _dec03, isWorkday: true));

    [Fact]
    public void MissedThreshold_IsTenMinutes() => Assert.Equal(10, ReminderPolicy.MissedThresholdMinutes);
}
