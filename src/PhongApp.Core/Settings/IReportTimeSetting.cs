namespace PhongApp.Core.Settings;

/// <summary>
/// Daily reminder time, edited in the general "Cài đặt" tab but stored by the DailyReport module
/// (settings section <c>dailyReport.reminderTime</c>).
/// </summary>
public interface IReportTimeSetting
{
    TimeOnly GetReminderTime();

    void SetReminderTime(TimeOnly time);
}
