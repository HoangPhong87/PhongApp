namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Why a Google sign-in or client-secrets import failed (PRD F6).</summary>
public enum AuthErrorCode
{
    None,
    ClientSecretsMissing,
    ClientSecretsInvalid,
    AccessDenied,
    AdminPolicyEnforced,
    Cancelled,
    Network,
    Unknown,
}
