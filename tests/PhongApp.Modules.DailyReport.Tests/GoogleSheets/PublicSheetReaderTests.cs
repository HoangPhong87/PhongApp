using System.Net;
using System.Net.Http;
using System.Text;
using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class PublicSheetReaderTests : IDisposable
{
    private const string Id = "sheet-id_123";

    private const string HtmlView =
        """
        <html><script>var items = [];items.push({name: "2026-11", pageUrl: "x", gid: "0",initialSheet: ("0" == gid)});
        items.push({name: "It\'s 1\x32", pageUrl: "https:\/\/docs.google.com\/x?a\x3db", gid: "1652386335",initialSheet: false});</script></html>
        """;

    private readonly FakeHandler _handler = new();
    private readonly HttpClient _http;
    private readonly PublicSheetReader _reader;

    public PublicSheetReaderTests()
    {
        _http = new HttpClient(_handler);
        _reader = new PublicSheetReader(_http);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _http.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public async Task GetTabsAsync_HtmlView_ParsesNamesAndGids()
    {
        _handler.Respond(HttpStatusCode.OK, HtmlView);

        var tabs = await _reader.GetTabsAsync(Id, Ct);

        Assert.Equal([new PublicSheetTab("2026-11", "0"), new PublicSheetTab("It's 12", "1652386335")], tabs);
        Assert.Equal("https://docs.google.com/spreadsheets/d/sheet-id_123/htmlview", _handler.LastUri?.ToString());
    }

    [Fact]
    public async Task GetTabsAsync_NoTabsInPage_Unknown()
    {
        _handler.Respond(HttpStatusCode.OK, "<html>nothing</html>");

        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => _reader.GetTabsAsync(Id, Ct));

        Assert.Equal(SheetsApiErrorKind.Unknown, ex.Kind);
    }

    [Fact]
    public async Task GetTabsAsync_RedirectedToSignIn_Forbidden()
    {
        _handler.Respond(HttpStatusCode.OK, "<html>Sign in</html>", finalUri: new Uri("https://accounts.google.com/ServiceLogin?continue=x"));

        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => _reader.GetTabsAsync(Id, Ct));

        Assert.Equal(SheetsApiErrorKind.Forbidden, ex.Kind);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, SheetsApiErrorKind.NotFound)]
    [InlineData(HttpStatusCode.Unauthorized, SheetsApiErrorKind.Forbidden)]
    [InlineData(HttpStatusCode.Forbidden, SheetsApiErrorKind.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests, SheetsApiErrorKind.Network)]
    [InlineData(HttpStatusCode.InternalServerError, SheetsApiErrorKind.Network)]
    [InlineData(HttpStatusCode.BadRequest, SheetsApiErrorKind.Unknown)]
    public async Task ReadTabAsync_HttpError_MapsKind(HttpStatusCode status, SheetsApiErrorKind expected)
    {
        _handler.Respond(status, "error");

        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => _reader.ReadTabAsync(Id, "0", Ct));

        Assert.Equal(expected, ex.Kind);
    }

    [Fact]
    public async Task ReadTabAsync_ConnectionFailure_Network()
    {
        _handler.Throw(new HttpRequestException("offline"));

        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => _reader.ReadTabAsync(Id, "0", Ct));

        Assert.Equal(SheetsApiErrorKind.Network, ex.Kind);
    }

    [Fact]
    public async Task ReadTabAsync_Timeout_Network()
    {
        _handler.Throw(new TaskCanceledException("timeout"));

        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => _reader.ReadTabAsync(Id, "0", Ct));

        Assert.Equal(SheetsApiErrorKind.Network, ex.Kind);
    }

    [Fact]
    public async Task ReadTabAsync_CallerCancelled_Rethrows()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        _handler.Respond(HttpStatusCode.OK, "a");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _reader.ReadTabAsync(Id, "0", cts.Token));
    }

    [Fact]
    public async Task ReadTabAsync_Csv_ParsesRowsFromExportUrl()
    {
        _handler.Respond(HttpStatusCode.OK, " ,Name,12/04\r\n11,Giap,\"a\nb\"\r\n");

        var rows = await _reader.ReadTabAsync(Id, "1652386335", Ct);

        Assert.Equal("https://docs.google.com/spreadsheets/d/sheet-id_123/export?format=csv&gid=1652386335", _handler.LastUri?.ToString());
        Assert.Equal(2, rows.Count);
        Assert.Equal("a\nb", rows[1][2]);
    }

    [Fact]
    public async Task ReadTabAsync_RedirectedToContentHost_ReadsCsv()
    {
        _handler.Respond(HttpStatusCode.OK, "a,b", finalUri: new Uri("https://doc-0c-b8-sheets.googleusercontent.com/export/x"));

        var rows = await _reader.ReadTabAsync(Id, "0", Ct);

        Assert.Equal(["a", "b"], rows[0]);
    }

    [Fact]
    public async Task ReadTabAsync_SignInPageInsteadOfCsv_Forbidden()
    {
        _handler.Respond(HttpStatusCode.OK, "<html>", finalUri: new Uri("https://accounts.google.com/v3/signin"));

        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => _reader.ReadTabAsync(Id, "0", Ct));

        Assert.Equal(SheetsApiErrorKind.Forbidden, ex.Kind);
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private Func<HttpRequestMessage, HttpResponseMessage> _respond = _ => new HttpResponseMessage(HttpStatusCode.OK);

        public Uri? LastUri { get; private set; }

        public void Respond(HttpStatusCode status, string body, Uri? finalUri = null) =>
            _respond = request => new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8),
                RequestMessage = finalUri is null ? request : new HttpRequestMessage(HttpMethod.Get, finalUri),
            };

        public void Throw(Exception ex) => _respond = _ => throw ex;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastUri = request.RequestUri;
            return Task.FromResult(_respond(request));
        }
    }
}
