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

    // 🔵 Intent: Match key (task 010): Trim → NFKC (full-width digits/hash → half-width) → upper-case invariant.
    public static string ToMatchKey(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        return raw.Trim().Normalize(NormalizationForm.FormKC).ToUpperInvariant();
    }
}
