using System.Buffers.Text;
using System.Text.Json;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>Reads the "email" claim of an OpenID id_token for display (no network, no signature check).</summary>
public static class IdTokenEmail
{
    // 🟡 Intent: Decision Q1 — display only. The token came straight from Google over TLS, so the payload is
    //    base64url-decoded without validating the signature. Anything malformed yields null.
    public static string? TryRead(string? idToken)
    {
        var parts = idToken?.Split('.');
        if (parts is not { Length: >= 2 } || parts[1].Length == 0)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("email", out var email)
                && email.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(email.GetString())
                    ? email.GetString()
                    : null;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
