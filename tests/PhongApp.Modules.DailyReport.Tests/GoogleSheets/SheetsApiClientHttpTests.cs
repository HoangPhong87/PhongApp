using System.Net;
using System.Text;
using Google.Apis.Http;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using NSubstitute;
using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

/// <summary>
/// Exercises the real request building of <see cref="SheetsApiClient"/> against a canned HTTP handler
/// (no network, no real Google API).
/// </summary>
public sealed class SheetsApiClientHttpTests : IDisposable
{
    private readonly StubHandler _handler = new();
    private readonly SheetsApiClient _client;

    public SheetsApiClientHttpTests()
    {
        var auth = Substitute.For<IGoogleAuthService>();
        auth.CreateSheetsServiceAsync(Arg.Any<CancellationToken>()).Returns(_ => new SheetsService(new BaseClientService.Initializer
        {
            HttpClientFactory = new StubFactory(_handler),
            ApplicationName = "PhongApp.Tests",
            GZipEnabled = false,
        }));
        _client = new SheetsApiClient(auth);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _handler.Dispose();

    [Fact]
    public async Task GetSheetTitlesAsync_RequestsTitlesOnly()
    {
        _handler.Respond("""{"sheets":[{"properties":{"title":"2026-10"}},{"properties":{"title":"2026-11"}},{}]}""");

        var titles = await _client.GetSheetTitlesAsync("sheet-id", Ct);

        Assert.Equal(["2026-10", "2026-11", ""], titles);
        var request = Assert.Single(_handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Contains("/spreadsheets/sheet-id", request.Uri, StringComparison.Ordinal);
        Assert.Contains("fields=sheets.properties.title", request.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BatchGetFormattedAsync_FormattedRowsForEveryRange()
    {
        _handler.Respond("""{"valueRanges":[{"range":"'2026-11'!A1:AH1","values":[["Tên","03"]]},{"range":"'2026-11'!A1:A40"}]}""");

        var values = await _client.BatchGetFormattedAsync("sheet-id", ["'2026-11'!1:1", "'2026-11'!A:A"], Ct);

        Assert.Equal(2, values.Count);
        Assert.Equal(["Tên", "03"], values[0].Rows[0]);
        Assert.Empty(values[1].Rows);
        var uri = Uri.UnescapeDataString(Assert.Single(_handler.Requests).Uri);
        Assert.Contains("/values:batchGet", uri, StringComparison.Ordinal);
        Assert.Contains("ranges='2026-11'!1:1", uri, StringComparison.Ordinal);
        Assert.Contains("ranges='2026-11'!A:A", uri, StringComparison.Ordinal);
        Assert.Contains("valueRenderOption=FORMATTED_VALUE", uri, StringComparison.Ordinal);
        Assert.Contains("majorDimension=ROWS", uri, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"range":"'2026-11'!E12"}""", null)]
    [InlineData("""{"range":"'2026-11'!E12","values":[[]]}""", null)]
    [InlineData("""{"range":"'2026-11'!E12","values":[["đã có"]]}""", "đã có")]
    public async Task GetCellAsync_EmptyOrValue(string json, string? expected)
    {
        _handler.Respond(json);

        Assert.Equal(expected, await _client.GetCellAsync("sheet-id", "'2026-11'!E12", Ct));
        Assert.Contains("valueRenderOption=FORMATTED_VALUE", Assert.Single(_handler.Requests).Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UpdateCellRawAsync_PutsRawSingleCell()
    {
        _handler.Respond("""{"updatedCells":1}""");

        await _client.UpdateCellRawAsync("sheet-id", "'2026-11'!E12", "=本日は #123", Ct);

        var request = Assert.Single(_handler.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Contains("valueInputOption=RAW", request.Uri, StringComparison.Ordinal);
        Assert.Contains("""[["=本日は #123"]]""", request.Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, SheetsApiErrorKind.Forbidden)]
    [InlineData(HttpStatusCode.NotFound, SheetsApiErrorKind.NotFound)]
    [InlineData(HttpStatusCode.BadRequest, SheetsApiErrorKind.Unknown)]
    public async Task ApiError_MappedByStatus(HttpStatusCode status, SheetsApiErrorKind expected)
    {
        _handler.Respond($$$"""{"error":{"code":{{{(int)status}}},"message":"denied","status":"X"}}""", status);

        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => _client.GetSheetTitlesAsync("sheet-id", Ct));

        Assert.Equal(expected, ex.Kind);
    }

    private sealed record RecordedRequest(HttpMethod Method, string Uri, string Body);

    private sealed class StubHandler : HttpMessageHandler
    {
        private string _json = "{}";
        private HttpStatusCode _status = HttpStatusCode.OK;

        public List<RecordedRequest> Requests { get; } = [];

        public void Respond(string json, HttpStatusCode status = HttpStatusCode.OK) => (_json, _status) = (json, status);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new RecordedRequest(request.Method, request.RequestUri!.ToString(), body));
            return new HttpResponseMessage(_status) { Content = new StringContent(_json, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : HttpClientFactory
    {
        protected override HttpMessageHandler CreateHandler(CreateHttpClientArgs args) => handler;
    }
}
