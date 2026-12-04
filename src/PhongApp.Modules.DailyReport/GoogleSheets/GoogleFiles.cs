namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>DPAPI-encrypted files kept in <c>IAppPaths.RoamingDir</c>, and the token-store user key.</summary>
public static class GoogleFiles
{
    public const string ClientFileName = "google-client.dat";

    public const string TokenFileName = "google-token.dat";

    /// <summary>The single local account: the key under which the OAuth token is stored.</summary>
    public const string UserKey = "user";
}
