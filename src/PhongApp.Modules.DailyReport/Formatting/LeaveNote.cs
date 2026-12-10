using System.Globalization;
using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.Formatting;

/// <summary>Text written to the Excel Note cell for a leave choice.</summary>
public static class LeaveNote
{
    // 🔵 Intent: Same notes as the old app: AM休 / PM休 / 用事 / "2時間休み" / 休み (no hours = whole day) / "" (no leave).
    public static string Build(LeaveKind kind, decimal? hours = null) => kind switch
    {
        LeaveKind.Am => "AM休",
        LeaveKind.Pm => "PM休",
        LeaveKind.Errand => "用事",
        LeaveKind.Hours when hours is > 0 => hours.Value.ToString("0.##", CultureInfo.InvariantCulture) + "時間休み",
        LeaveKind.Hours => "休み",
        _ => "",
    };
}
