namespace PhongApp.Core.Platform;

/// <summary>Encrypts secrets (e.g. the Google refresh token) for the current Windows user.</summary>
public interface ISecretProtector
{
    byte[] Protect(byte[] plaintext);

    /// <summary>Throws <see cref="System.Security.Cryptography.CryptographicException"/> for tampered or foreign data.</summary>
    byte[] Unprotect(byte[] ciphertext);
}
