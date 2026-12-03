using PhongApp.Core.Settings;

namespace PhongApp.Core.Time;

public sealed class WorkdayCalendar(ISettingsStore settings) : IWorkdayCalendar
{
    // 🔵 Intent: PRD T04 — Monday–Friday minus holidays. 🟡 Holidays are read from settings on every call
    //    (no cache), so edits in the Settings tab apply immediately; the list is small, so Contains is enough.
    public bool IsWorkday(DateOnly day) =>
        day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
        && !settings.Current.General.Holidays.Contains(day);
}
