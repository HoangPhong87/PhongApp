using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace PhongApp.Modules.DailyReport.Settings;

/// <summary>Extracts the spreadsheet ID from a Google Sheets link.</summary>
public static partial class SpreadsheetUrlParser
{
    // 🔵 Intent: /spreadsheets/d/{id} (§5.2). 🟡 Only https://docs.google.com links are accepted, and the
    //    "/u/{n}/" account segment is allowed, so a pasted link from any signed-in account works.
    public static bool TryGetId(string? url, [NotNullWhen(true)] out string? spreadsheetId)
    {
        spreadsheetId = null;
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.Host.Equals("docs.google.com", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var match = IdPattern().Match(uri.AbsolutePath);
        if (!match.Success)
        {
            return false;
        }

        spreadsheetId = match.Groups[1].Value;
        return true;
    }

    [GeneratedRegex("^/spreadsheets/(?:u/[0-9]+/)?d/([a-zA-Z0-9_-]+)")]
    private static partial Regex IdPattern();
}
