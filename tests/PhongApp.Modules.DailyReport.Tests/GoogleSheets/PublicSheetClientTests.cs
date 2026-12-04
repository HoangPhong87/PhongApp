using NSubstitute;
using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class PublicSheetClientTests
{
    private const string Id = "sheet-id";
    private const string Gid = "1652386335";

    private readonly IPublicSheetReader _reader = Substitute.For<IPublicSheetReader>();
    private readonly ISheetCellTyper _typer = Substitute.For<ISheetCellTyper>();
    private readonly List<TimeSpan> _delays = [];
    private readonly PublicSheetClient _client;

    public PublicSheetClientTests()
    {
        _reader.GetTabsAsync(Id, Arg.Any<CancellationToken>())
            .Returns([new PublicSheetTab("2026-11", "0"), new PublicSheetTab("2026-12", Gid)]);
        TabReturns(Grid());
        _typer.TypeIntoEmptyCellAsync(default!, default!, default!, default!, Ct).ReturnsForAnyArgs(true);
        _client = new PublicSheetClient(_reader, _typer, (delay, _) =>
        {
            _delays.Add(delay);
            return Task.CompletedTask;
        });
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetSheetTitlesAsync_ReturnsTabTitles()
    {
        var titles = await _client.GetSheetTitlesAsync(Id, Ct);

        Assert.Equal(["2026-11", "2026-12"], titles);
    }

    [Fact]
    public async Task BatchGetFormattedAsync_RowAndColumnRanges_SliceTheTabOnce()
    {
        var values = await _client.BatchGetFormattedAsync(Id, ["'2026-12'!1:1", "'2026-12'!B:B"], Ct);

        Assert.Equal([" ", "Name", "12/03", "12/04"], values[0].Rows[0]);
        Assert.Equal(["Name", "Alice", "Bob", ""], values[1].Rows.Select(r => r[0]));
        Assert.Equal("'2026-12'!1:1", values[0].Range);
        await _reader.Received(1).ReadTabAsync(Id, Gid, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BatchGetFormattedAsync_RowBeyondGrid_NoRows()
    {
        var values = await _client.BatchGetFormattedAsync(Id, ["'2026-12'!40:40"], Ct);

        Assert.Empty(values[0].Rows);
    }

    [Fact]
    public async Task BatchGetFormattedAsync_UnknownTab_NotFound()
    {
        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => _client.BatchGetFormattedAsync(Id, ["'2027-01'!1:1"], Ct));

        Assert.Equal(SheetsApiErrorKind.NotFound, ex.Kind);
    }

    [Theory]
    [InlineData("'2026-12'!C2", "done")]
    [InlineData("'2026-12'!D2", "")]
    [InlineData("'2026-12'!Z2", null)]
    [InlineData("'2026-12'!D99", null)]
    public async Task GetCellAsync_ReturnsValueOrNull(string range, string? expected)
    {
        Assert.Equal(expected, await _client.GetCellAsync(Id, range, Ct));
    }

    [Fact]
    public async Task GetCellAsync_QuotedTabWithApostrophe_Resolved()
    {
        _reader.GetTabsAsync(Id, Arg.Any<CancellationToken>()).Returns([new PublicSheetTab("It's", "7")]);
        _reader.ReadTabAsync(Id, "7", Arg.Any<CancellationToken>()).Returns(Grid());

        Assert.Equal("done", await _client.GetCellAsync(Id, "'It''s'!C2", Ct));
    }

    [Fact]
    public async Task UpdateCellRawAsync_TypesIntoTabCellThenConfirms()
    {
        var text = "・当日の実績: A\n・課題: 無し";
        TabReturns(Grid(), Grid(d2: text));

        await _client.UpdateCellRawAsync(Id, "'2026-12'!D2", text, Ct);

        await _typer.Received(1).TypeIntoEmptyCellAsync(Id, Gid, "D2", text, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateCellRawAsync_CrLf_TypedAsLf()
    {
        TabReturns(Grid(d2: "a\nb"));

        await _client.UpdateCellRawAsync(Id, "'2026-12'!D2", "a\r\nb", Ct);

        await _typer.Received(1).TypeIntoEmptyCellAsync(Id, Gid, "D2", "a\nb", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("=SUM(1)")]
    [InlineData("+1")]
    [InlineData("-x")]
    [InlineData("@me")]
    [InlineData("123")]
    [InlineData("12/04")]
    public async Task UpdateCellRawAsync_TextSheetsWouldInterpret_TypedWithApostrophe(string text)
    {
        TabReturns(Grid(d2: text));

        await _client.UpdateCellRawAsync(Id, "'2026-12'!D2", text, Ct);

        await _typer.Received(1).TypeIntoEmptyCellAsync(Id, Gid, "D2", "'" + text, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateCellRawAsync_ConfirmedAfterRetries_WaitsBetweenReads()
    {
        TabReturns(Grid(), Grid(), Grid(d2: "ok"));

        await _client.UpdateCellRawAsync(Id, "'2026-12'!D2", "ok", Ct);

        Assert.Equal(2, _delays.Count);
    }

    [Fact]
    public async Task UpdateCellRawAsync_NeverConfirmed_Unknown()
    {
        TabReturns(Grid());

        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => _client.UpdateCellRawAsync(Id, "'2026-12'!D2", "ok", Ct));

        Assert.Equal(SheetsApiErrorKind.Unknown, ex.Kind);
        Assert.Equal(PublicSheetClient.ConfirmAttempts - 1, _delays.Count);
    }

    [Fact]
    public async Task UpdateCellRawAsync_CellFilledInBrowser_UnknownAndNotConfirmed()
    {
        _typer.TypeIntoEmptyCellAsync(default!, default!, default!, default!, Ct).ReturnsForAnyArgs(false);

        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => _client.UpdateCellRawAsync(Id, "'2026-12'!D2", "ok", Ct));

        Assert.Equal(SheetsApiErrorKind.Unknown, ex.Kind);
        await _reader.DidNotReceive().ReadTabAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateCellRawAsync_InvalidRange_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _client.UpdateCellRawAsync(Id, "'2026-12'!1:1", "x", Ct));
    }

    private static IReadOnlyList<IReadOnlyList<string>> Grid(string d2 = "") =>
    [
        [" ", "Name", "12/03", "12/04"],
        ["1", "Alice", "done", d2],
        ["2", "Bob"],
        ["3", ""],
    ];

    private void TabReturns(IReadOnlyList<IReadOnlyList<string>> first, params IReadOnlyList<IReadOnlyList<string>>[] then) =>
        _reader.ReadTabAsync(Id, Gid, Arg.Any<CancellationToken>()).Returns(first, then);
}
