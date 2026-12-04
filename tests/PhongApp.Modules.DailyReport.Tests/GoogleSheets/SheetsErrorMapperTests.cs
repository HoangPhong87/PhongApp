using System.Net;
using Google;
using Google.Apis.Auth.OAuth2.Responses;
using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class SheetsErrorMapperTests
{
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, SheetsApiErrorKind.AuthExpired)]
    [InlineData(HttpStatusCode.Forbidden, SheetsApiErrorKind.Forbidden)]
    [InlineData(HttpStatusCode.NotFound, SheetsApiErrorKind.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests, SheetsApiErrorKind.Network)]
    [InlineData(HttpStatusCode.RequestTimeout, SheetsApiErrorKind.Network)]
    [InlineData(HttpStatusCode.InternalServerError, SheetsApiErrorKind.Network)]
    [InlineData(HttpStatusCode.ServiceUnavailable, SheetsApiErrorKind.Network)]
    [InlineData(HttpStatusCode.BadRequest, SheetsApiErrorKind.Unknown)]
    public void Map_GoogleApiException_ByStatus(HttpStatusCode status, SheetsApiErrorKind expected)
    {
        var source = new GoogleApiException("Sheets", "api error") { HttpStatusCode = status };

        var mapped = SheetsErrorMapper.Map(source);

        Assert.Equal(expected, mapped.Kind);
        Assert.Same(source, mapped.InnerException);
    }

    [Theory]
    [InlineData("invalid_grant")]
    [InlineData("unauthorized_client")]
    public void Map_TokenResponseException_AuthExpired(string error) =>
        Assert.Equal(
            SheetsApiErrorKind.AuthExpired,
            SheetsErrorMapper.Map(new TokenResponseException(new TokenErrorResponse { Error = error })).Kind);

    [Fact]
    public void Map_HttpRequestException_Network() =>
        Assert.Equal(SheetsApiErrorKind.Network, SheetsErrorMapper.Map(new HttpRequestException("offline")).Kind);

    [Fact]
    public void Map_TaskCanceled_Network() =>
        Assert.Equal(SheetsApiErrorKind.Network, SheetsErrorMapper.Map(new TaskCanceledException("timeout")).Kind);

    [Fact]
    public void Map_InvalidOperation_Unknown()
    {
        var source = new InvalidOperationException("boom");

        var mapped = SheetsErrorMapper.Map(source);

        Assert.Equal(SheetsApiErrorKind.Unknown, mapped.Kind);
        Assert.Same(source, mapped.InnerException);
    }

    [Fact]
    public void Map_SheetsApiException_ReturnedUnchanged()
    {
        var source = new SheetsApiException(SheetsApiErrorKind.NotSignedIn, "no token");

        Assert.Same(source, SheetsErrorMapper.Map(source));
    }

    [Fact]
    public void Map_Null_Throws() => Assert.Throws<ArgumentNullException>(() => SheetsErrorMapper.Map(null!));
}
