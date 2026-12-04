using System.Globalization;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Parses the hours text of a popup row.</summary>
public static class HoursParser
{
    private const NumberStyles Styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;

    // 🔵 Intent: Accept both '.' and ',' as the decimal separator (InvariantCulture), no thousands separators.
    //    🟡 A leading sign is allowed so "-1" parses and the validator reports a range error instead of "not a number".
    public static bool TryParse(string? text, out decimal hours)
    {
        hours = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var normalized = text.Trim().Replace(',', '.');
        return decimal.TryParse(normalized, Styles, CultureInfo.InvariantCulture, out hours);
    }
}
