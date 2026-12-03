namespace PhongApp.Core.Time;

/// <summary>Decides which days need a daily report.</summary>
public interface IWorkdayCalendar
{
    /// <summary>True for Monday–Friday that are not user-entered holidays.</summary>
    bool IsWorkday(DateOnly day);
}
