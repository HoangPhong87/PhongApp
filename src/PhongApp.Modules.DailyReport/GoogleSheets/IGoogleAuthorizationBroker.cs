using Google.Apis.Auth.OAuth2;
using Google.Apis.Util.Store;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Seam over the interactive OAuth loopback sign-in (opens the browser).</summary>
public interface IGoogleAuthorizationBroker
{
    Task<UserCredential> AuthorizeAsync(ClientSecrets secrets, IReadOnlyList<string> scopes, IDataStore store, CancellationToken ct);
}
