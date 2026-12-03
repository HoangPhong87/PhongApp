using System.Security.Cryptography;
using System.Text;
using PhongApp.Core.Platform;

namespace PhongApp.Core.Tests.Platform;

public sealed class DpapiProtectorTests
{
    private static readonly byte[] _secret = Encoding.UTF8.GetBytes("refresh-token-123");

    private readonly DpapiProtector _protector = new();

    [Fact]
    public void Unprotect_ProtectedBytes_ReturnsOriginal()
    {
        var ciphertext = _protector.Protect(_secret);

        Assert.Equal(_secret, _protector.Unprotect(ciphertext));
    }

    [Fact]
    public void Protect_Secret_CiphertextDoesNotContainPlaintext()
    {
        var ciphertext = _protector.Protect(_secret);

        Assert.Equal(-1, ciphertext.AsSpan().IndexOf(_secret));
    }

    [Fact]
    public void Unprotect_TamperedCiphertext_ThrowsCryptographicException()
    {
        var ciphertext = _protector.Protect(_secret);
        ciphertext[ciphertext.Length / 2] ^= 0xFF;

        Assert.ThrowsAny<CryptographicException>(() => _protector.Unprotect(ciphertext));
    }

    [Fact]
    public void Unprotect_DataProtectedWithoutAppEntropy_Throws()
    {
        var foreign = ProtectedData.Protect(_secret, null, DataProtectionScope.CurrentUser);

        Assert.ThrowsAny<CryptographicException>(() => _protector.Unprotect(foreign));
    }
}
