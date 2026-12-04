using System.Globalization;

namespace PhongApp.Modules.DailyReport.Formatting;

/// <summary>Formats decimal hours as "h:mm" for summaries and the clipboard text.</summary>
public static class HoursText
{
    // 🔵 Intent: Round to the nearest minute (AwayFromZero), e.g. 1.33 → "1:20", 0.25 → "0:15".
    public static string ToHmm(decimal hours)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(hours);
        var totalMinutes = (long)Math.Round(hours * 60m, 0, MidpointRounding.AwayFromZero);
        return string.Create(CultureInfo.InvariantCulture, $"{totalMinutes / 60}:{totalMinutes % 60:00}");
    }
}
