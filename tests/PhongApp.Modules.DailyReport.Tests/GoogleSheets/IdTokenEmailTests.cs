using System.Text;
using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class IdTokenEmailTests
{
    [Fact]
    public void TryRead_PayloadWithEmail_ReturnsEmail() =>
        Assert.Equal("user@example.com", IdTokenEmail.TryRead(Jwt("""{"email":"user@example.com","email_verified":true}""")));

    [Fact]
    public void TryRead_PayloadNeedingPadding_ReturnsEmail() =>
        Assert.Equal("ab@example.com", IdTokenEmail.TryRead(Jwt("""{"email":"ab@example.com"}""")));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("onlyonepart")]
    [InlineData("a.%%%.c")]
    public void TryRead_Malformed_ReturnsNull(string? token) => Assert.Null(IdTokenEmail.TryRead(token));

    [Theory]
    [InlineData("""{"sub":"1"}""")]
    [InlineData("""{"email":123}""")]
    [InlineData("""{"email":"  "}""")]
    [InlineData("[1,2]")]
    [InlineData("not json")]
    public void TryRead_NoUsableEmail_ReturnsNull(string payload) => Assert.Null(IdTokenEmail.TryRead(Jwt(payload)));

    private static string Jwt(string payloadJson) =>
        $"h.{Convert.ToBase64String(Encoding.UTF8.GetBytes(payloadJson)).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.s";
}
