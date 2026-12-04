using System.Net;
using System.Net.Http;
using Google;
using Google.Apis.Auth.OAuth2.Responses;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Turns any exception from the Google client libraries into a categorized <see cref="SheetsApiException"/>.</summary>
public static class SheetsErrorMapper
{
    // 🔵 Intent: PRD §5.3 error table — 401/refresh failure → sign in again, 403 → no access to the sheet,
    //    404 → wrong spreadsheet. 🟡 429/408/5xx and timeouts are temporary → Network ("thử lại").
    //    Pure: the caller decides whether a cancellation was its own (and rethrows it before calling this).
    public static SheetsApiException Map(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);

        return ex switch
        {
            SheetsApiException sheets => sheets,
            GoogleApiException api => new SheetsApiException(FromStatus(api.HttpStatusCode), $"Google API {(int)api.HttpStatusCode}: {api.Message}", ex),
            TokenResponseException token => new SheetsApiException(SheetsApiErrorKind.AuthExpired, $"Token refresh failed: {token.Error?.Error}", ex),
            HttpRequestException or OperationCanceledException => new SheetsApiException(SheetsApiErrorKind.Network, ex.Message, ex),
            _ => new SheetsApiException(SheetsApiErrorKind.Unknown, ex.Message, ex),
        };
    }

    private static SheetsApiErrorKind FromStatus(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => SheetsApiErrorKind.AuthExpired,
        HttpStatusCode.Forbidden => SheetsApiErrorKind.Forbidden,
        HttpStatusCode.NotFound => SheetsApiErrorKind.NotFound,
        HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests => SheetsApiErrorKind.Network,
        >= HttpStatusCode.InternalServerError => SheetsApiErrorKind.Network,
        _ => SheetsApiErrorKind.Unknown,
    };
}
