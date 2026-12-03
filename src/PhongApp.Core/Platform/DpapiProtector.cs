using System.Security.Cryptography;

namespace PhongApp.Core.Platform;

public sealed class DpapiProtector : ISecretProtector
{
    // 🟡 Intent: Fixed app entropy so other apps of the same user cannot unprotect our blobs by calling DPAPI
    //    without it. It is not a secret; changing it invalidates stored tokens (user signs in again).
    private static readonly byte[] _entropy = "PhongApp/secret-protector/v1"u8.ToArray();

    // 🔵 Intent: PRD §4.2 — DPAPI, CurrentUser scope: only this Windows user on this machine can decrypt.
    public byte[] Protect(byte[] plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        return ProtectedData.Protect(plaintext, _entropy, DataProtectionScope.CurrentUser);
    }

    // 🔵 Intent: Tampered or foreign data surfaces as CryptographicException; callers treat it as "not signed in".
    public byte[] Unprotect(byte[] ciphertext)
    {
        ArgumentNullException.ThrowIfNull(ciphertext);
        return ProtectedData.Unprotect(ciphertext, _entropy, DataProtectionScope.CurrentUser);
    }
}
