using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>
/// <see cref="IPublicSheetReader"/> over the public endpoints of Google Sheets: <c>htmlview</c> for the tab list and
/// <c>export?format=csv</c> for a tab. No credentials are sent.
/// </summary>
public sealed partial class PublicSheetReader(HttpClient http) : IPublicSheetReader
{
    private const string BaseUrl = "https://docs.google.com/spreadsheets/d/";

    // 🔵 Intent: The read-only HTML view lists every tab as items.push({name: "...", ..., gid: "..."}).
    public async Task<IReadOnlyList<PublicSheetTab>> GetTabsAsync(string spreadsheetId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spreadsheetId);
        var html = await GetStringAsync($"{BaseUrl}{Uri.EscapeDataString(spreadsheetId)}/htmlview", ct);
        var tabs = TabPattern().Matches(html)
            .Select(m => new PublicSheetTab(UnescapeJs(m.Groups["name"].Value), m.Groups["gid"].Value))
            .ToList();
        return tabs.Count > 0
            ? tabs
            : throw new SheetsApiException(SheetsApiErrorKind.Unknown, "No tabs found in the spreadsheet's HTML view.");
    }

    // 🔵 Intent: The CSV export is what the user sees (formatted values) and works without signing in.
    public async Task<IReadOnlyList<IReadOnlyList<string>>> ReadTabAsync(string spreadsheetId, string gid, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spreadsheetId);
        ArgumentException.ThrowIfNullOrWhiteSpace(gid);
        var csv = await GetStringAsync(
            $"{BaseUrl}{Uri.EscapeDataString(spreadsheetId)}/export?format=csv&gid={Uri.EscapeDataString(gid)}", ct);
        return CsvTable.Parse(csv);
    }

    // 🟡 Intent: A sheet that is not shared publicly redirects to the Google sign-in page (200) or answers 401/403;
    //    both mean "not public" (Forbidden). Temporary failures (5xx, 429, timeouts) are Network ("thử lại").
    private async Task<string> GetStringAsync(string url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(new Uri(url), ct);
            // The CSV export legitimately redirects to *.googleusercontent.com; only the sign-in page means "not public".
            if (response.RequestMessage?.RequestUri is { } final && string.Equals(final.Host, "accounts.google.com", StringComparison.OrdinalIgnoreCase))
            {
                throw new SheetsApiException(SheetsApiErrorKind.Forbidden, $"Redirected to {final.Host}: the sheet is not shared publicly.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new SheetsApiException(FromStatus(response.StatusCode), $"HTTP {(int)response.StatusCode}");
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            throw new SheetsApiException(SheetsApiErrorKind.Network, ex.Message, ex);
        }
    }

    private static SheetsApiErrorKind FromStatus(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => SheetsApiErrorKind.Forbidden,
        HttpStatusCode.NotFound => SheetsApiErrorKind.NotFound,
        HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests => SheetsApiErrorKind.Network,
        >= HttpStatusCode.InternalServerError => SheetsApiErrorKind.Network,
        _ => SheetsApiErrorKind.Unknown,
    };

    // 🟡 Intent: Tab names are JavaScript string literals (\xHH, \uHHHH, \', \", \\, \/).
    private static string UnescapeJs(string value) =>
        JsEscapePattern().Replace(value, m => m.Groups["hex"].Success
            ? ((char)int.Parse(m.Groups["hex"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString()
            : m.Groups["char"].Value);

    [GeneratedRegex(@"items\.push\(\{name: ""(?<name>(?:[^""\\]|\\.)*)"",[^}]*?gid: ""(?<gid>\d+)""")]
    private static partial Regex TabPattern();

    [GeneratedRegex(@"\\(?:x(?<hex>[0-9A-Fa-f]{2})|u(?<hex>[0-9A-Fa-f]{4})|(?<char>.))")]
    private static partial Regex JsEscapePattern();
}
