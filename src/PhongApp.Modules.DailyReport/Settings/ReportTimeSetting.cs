using PhongApp.Core.Settings;

namespace PhongApp.Modules.DailyReport.Settings;

// 🔵 Intent: Decision Q5 — the reminder time is edited in the general tab but stored in dailyReport.reminderTime.
//    Set changes only that field (load, `with`, save).
public sealed class ReportTimeSetting(IDailyReportSettingsAccessor accessor) : IReportTimeSetting
{
    public TimeOnly GetReminderTime() => accessor.Load().ReminderTime;

    public void SetReminderTime(TimeOnly time) => accessor.Save(accessor.Load() with { ReminderTime = time });
}
