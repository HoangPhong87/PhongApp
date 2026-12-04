using Google.Apis.Sheets.v4;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Google OAuth for the daily report: client-secrets import, sign-in/out and authorized Sheets clients (PRD F6).</summary>
public interface IGoogleAuthService
{
    /// <summary>An OAuth Desktop client JSON has been imported.</summary>
    bool HasClientSecrets { get; }

    /// <summary>A stored token with a refresh token exists.</summary>
    bool IsSignedIn { get; }

    /// <summary>The "email" claim of the stored id_token, or null when unavailable (UI shows "Đã đăng nhập").</summary>
    string? SignedInEmail { get; }

    /// <summary>Raised after an import, sign-in or sign-out changed the values above.</summary>
    event EventHandler? StatusChanged;

    /// <summary>Validates an "installed" client JSON and stores it DPAPI-encrypted.</summary>
    Task<AuthOperationResult> ImportClientSecretsAsync(string jsonFilePath, CancellationToken ct);

    /// <summary>Interactive browser sign-in (loopback); failures are results, not exceptions.</summary>
    Task<AuthOperationResult> SignInAsync(CancellationToken ct);

    /// <summary>Deletes the stored token (the client secrets are kept).</summary>
    Task SignOutAsync(CancellationToken ct);

    /// <summary>A Sheets client using the stored token (no browser). Throws <see cref="SheetsApiException"/> (NotSignedIn).</summary>
    Task<SheetsService> CreateSheetsServiceAsync(CancellationToken ct);
}
