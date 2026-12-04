using Google.Apis.Auth.OAuth2;
using Google.Apis.Util.Store;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Real browser sign-in: Google's installed-app flow with the default loopback <c>LocalServerCodeReceiver</c>.</summary>
public sealed class GoogleAuthorizationBroker : IGoogleAuthorizationBroker
{
    // 🔵 Intent: Task notes — GoogleWebAuthorizationBroker with the loopback receiver; the token is saved to the
    //    given (DPAPI) store under the single user key. Verified manually (MC-D), not by unit tests.
    public Task<UserCredential> AuthorizeAsync(ClientSecrets secrets, IReadOnlyList<string> scopes, IDataStore store, CancellationToken ct) =>
        GoogleWebAuthorizationBroker.AuthorizeAsync(secrets, scopes, GoogleFiles.UserKey, ct, store);
}
