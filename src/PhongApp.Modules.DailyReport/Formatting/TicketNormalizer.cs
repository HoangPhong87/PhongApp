using System.Text;

namespace PhongApp.Modules.DailyReport.Formatting;

/// <summary>Normalizes ticket codes for output and for matching against existing Excel rows.</summary>
public static class TicketNormalizer
{
    // 🔵 Intent: Output form (task 010): trimmed (incl. full-width spaces), full-width '＃' → '#'; the rest is kept as typed.
    public static string ToOutput(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        return raw.Trim().Replace('＃', '#');
    }

    // 🔵 Intent: Match key: NFKC (full-width digits/hash → half-width), then every whitespace and '#' removed, upper-case
    //    invariant — like the old app, "Refactor + free test" matches "Refactor +free test" and "277895" matches "#277895".
    public static string ToMatchKey(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        var normalized = raw.Normalize(NormalizationForm.FormKC);
        var key = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (!char.IsWhiteSpace(c) && c != '#')
            {
                key.Append(char.ToUpperInvariant(c));
            }
        }

        return key.ToString();
    }
}
