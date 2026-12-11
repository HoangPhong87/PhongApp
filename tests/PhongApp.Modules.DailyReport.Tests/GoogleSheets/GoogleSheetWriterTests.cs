using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class GoogleSheetWriterTests
{
    private const string Id = "FAKE-id_123";
    private static readonly DateOnly _dec03 = new(2026, 12, 3);
    private static readonly string[] _expectedRanges = ["'2026-12'!1:1", "'2026-12'!B:B"];

    private static readonly SheetSettings _settings = new()
    {
        SpreadsheetUrl = $"https://docs.google.com/spreadsheets/d/{Id}/edit",
        PersonName = "Test User A",
        TabNameFormat = "yyyy-MM",
        HeaderRow = 1,
        NameColumn = "B",
        DateHeaderFormat = "MM/dd",
    };

    private readonly ISheetClient _client = Substitute.For<ISheetClient>();
    private readonly GoogleSheetWriter _writer;

    public GoogleSheetWriterTests()
    {
        _writer = new GoogleSheetWriter(_client, NullLogger<GoogleSheetWriter>.Instance);
        Titles("Template", "2026-11", "2026-12");
        Sheet(["", "Name", "12/01", "12/02", "12/03"], "Name", "Test User B", "Test User A");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PrecheckAsync_HappyPath_TargetCell()
    {
        var result = await _writer.PrecheckAsync(_dec03, _settings, Ct);

        Assert.True(result.IsOk);
        Assert.Equal(new SheetTarget(Id, "2026-12", "E3"), result.Target);
        Assert.Equal("'2026-12'!E3", result.Target!.RangeA1);
        await _client.Received(1).ReadRangesAsync(
            Id, Arg.Is<IReadOnlyList<string>>(r => r.SequenceEqual(_expectedRanges)), Arg.Any<CancellationToken>());
        await _client.Received(1).GetCellAsync(Id, "'2026-12'!E3", Arg.Any<CancellationToken>());
        await _client.DidNotReceiveWithAnyArgs().WriteEmptyCellAsync(default!, default!, default!, Ct);
    }

    [Fact]
    public async Task PrecheckAsync_HeaderSkipsWeekend_FindsMonday()
    {
        Sheet(["", "Name", "12/04", "12/07"], "Name", "Test User A");

        var result = await _writer.PrecheckAsync(new DateOnly(2026, 12, 7), _settings, Ct);

        Assert.Equal("D2", result.Target?.CellA1);
    }

    [Fact]
    public async Task PrecheckAsync_HeaderCellsTrimmed()
    {
        Sheet(["", "Name", " 12/03 "], "Name", "Test User A");

        Assert.Equal("C2", (await _writer.PrecheckAsync(_dec03, _settings, Ct)).Target?.CellA1);
    }

    [Fact]
    public async Task PrecheckAsync_ThirtiethColumn_AD()
    {
        var header = Enumerable.Range(1, 29).Select(i => $"x{i}").Append("12/03").ToArray();
        Sheet(header, "Name", "Test User A");

        Assert.Equal("AD2", (await _writer.PrecheckAsync(_dec03, _settings, Ct)).Target?.CellA1);
    }

    [Fact]
    public async Task PrecheckAsync_TabMissing_TabNotFoundWithoutReadingRanges()
    {
        Titles("Template", "2026-11");

        var result = await _writer.PrecheckAsync(_dec03, _settings, Ct);

        var issue = AssertSingleIssue(result, PrecheckIssueCode.TabNotFound);
        Assert.Equal("Không có tab '2026-12' trong Sheet.", issue.Message);
        await _client.DidNotReceiveWithAnyArgs().ReadRangesAsync(default!, default!, Ct);
    }

    [Fact]
    public async Task PrecheckAsync_NameTrimmedAndCaseInsensitive()
    {
        Sheet(["", "Name", "12/03"], "Name", "  test user a ");

        Assert.Equal("C2", (await _writer.PrecheckAsync(_dec03, _settings, Ct)).Target?.CellA1);
    }

    [Fact]
    public async Task PrecheckAsync_NameAbsent_NameRowNotFound()
    {
        Sheet(["", "Name", "12/03"], "Name", "Test User B");

        var issue = AssertSingleIssue(await _writer.PrecheckAsync(_dec03, _settings, Ct), PrecheckIssueCode.NameRowNotFound);

        Assert.Contains("'Test User A'", issue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PrecheckAsync_NameOnlyInHeaderRow_NotMatched()
    {
        Sheet(["", "Test User A", "12/03"], "Test User A", "Test User B");

        AssertSingleIssue(await _writer.PrecheckAsync(_dec03, _settings, Ct), PrecheckIssueCode.NameRowNotFound);
    }

    [Fact]
    public async Task PrecheckAsync_DateAbsent_DateColumnNotFound()
    {
        Sheet(["", "Name", "12/01", "12/02"], "Name", "Test User A");

        var issue = AssertSingleIssue(await _writer.PrecheckAsync(_dec03, _settings, Ct), PrecheckIssueCode.DateColumnNotFound);

        Assert.StartsWith("Không tìm thấy cột ngày '12/03'", issue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PrecheckAsync_DateAndNameAbsent_BothReported()
    {
        Sheet(["", "Name"], "Name");

        var result = await _writer.PrecheckAsync(_dec03, _settings, Ct);

        Assert.Equal(
            [PrecheckIssueCode.DateColumnNotFound, PrecheckIssueCode.NameRowNotFound],
            result.Issues.Select(i => i.Code));
        await _client.DidNotReceiveWithAnyArgs().GetCellAsync(default!, default!, Ct);
    }

    [Fact]
    public async Task PrecheckAsync_TwoMatchingNames_DuplicateNameRow()
    {
        Sheet(["", "Name", "12/03"], "Name", "Test User A", "TEST USER A");

        AssertSingleIssue(await _writer.PrecheckAsync(_dec03, _settings, Ct), PrecheckIssueCode.DuplicateNameRow);
    }

    [Fact]
    public async Task PrecheckAsync_TwoMatchingDates_DuplicateDateColumn()
    {
        Sheet(["", "Name", "12/03", "12/03"], "Name", "Test User A");

        AssertSingleIssue(await _writer.PrecheckAsync(_dec03, _settings, Ct), PrecheckIssueCode.DuplicateDateColumn);
    }

    [Fact]
    public async Task PrecheckAsync_EmptySheetValues_BothNotFound()
    {
        _client.ReadRangesAsync(default!, default!, Ct).ReturnsForAnyArgs(
            Task.FromResult<IReadOnlyList<SheetValues>>([new SheetValues("'2026-12'!A1:Z1", []), new SheetValues("'2026-12'!B1:B1000", [[]])]));

        var result = await _writer.PrecheckAsync(_dec03, _settings, Ct);

        Assert.Equal(2, result.Issues.Count);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData(" ")]
    public async Task PrecheckAsync_CellNotEmpty_SheetCellNotEmpty(string existing)
    {
        _client.GetCellAsync(Id, "'2026-12'!E3", Arg.Any<CancellationToken>()).Returns(existing);

        var result = await _writer.PrecheckAsync(_dec03, _settings, Ct);

        var issue = AssertSingleIssue(result, PrecheckIssueCode.SheetCellNotEmpty);
        Assert.Equal("'2026-12'!E3", issue.CellAddress);
        Assert.Equal("Ô '2026-12'!E3 đã có nội dung, không ghi.", issue.Message);
    }

    [Theory]
    [InlineData(
        SheetErrorKind.Forbidden,
        PrecheckIssueCode.GoogleForbidden,
        "Sheet chưa cho phép chỉnh sửa công khai. Chủ Sheet cần đặt chia sẻ \"Bất kỳ ai có đường liên kết\" với quyền Người chỉnh sửa.")]
    [InlineData(SheetErrorKind.BrowserUnavailable, PrecheckIssueCode.BrowserUnavailable, null)]
    [InlineData(SheetErrorKind.Network, PrecheckIssueCode.GoogleNetworkError, "Không kết nối được Google. Kiểm tra mạng rồi Thử lại.")]
    [InlineData(SheetErrorKind.NotFound, PrecheckIssueCode.SpreadsheetNotFound, "Không tìm thấy spreadsheet. Kiểm tra lại link.")]
    [InlineData(SheetErrorKind.Unknown, PrecheckIssueCode.SheetUnexpectedError, null)]
    public async Task PrecheckAsync_AccessError_MappedIssue(SheetErrorKind kind, PrecheckIssueCode code, string? message)
    {
        _client.GetTabTitlesAsync(default!, Ct).ReturnsForAnyArgs(Task.FromException<IReadOnlyList<string>>(new SheetAccessException(kind, "x")));

        var issue = AssertSingleIssue(await _writer.PrecheckAsync(_dec03, _settings, Ct), code);

        Assert.Equal(IssueTarget.Sheet, issue.Target);
        Assert.False(string.IsNullOrWhiteSpace(issue.Message));
        if (message is not null)
        {
            Assert.Equal(message, issue.Message);
        }
    }

    [Fact]
    public async Task PrecheckAsync_ErrorOnReadRanges_Mapped()
    {
        _client.ReadRangesAsync(default!, default!, Ct)
            .ReturnsForAnyArgs(Task.FromException<IReadOnlyList<SheetValues>>(new SheetAccessException(SheetErrorKind.Network, "x")));

        AssertSingleIssue(await _writer.PrecheckAsync(_dec03, _settings, Ct), PrecheckIssueCode.GoogleNetworkError);
    }

    [Fact]
    public async Task PrecheckAsync_InvalidUrl_NoSheetAccess()
    {
        var result = await _writer.PrecheckAsync(_dec03, _settings with { SpreadsheetUrl = "https://example.com/not-a-sheet" }, Ct);

        AssertSingleIssue(result, PrecheckIssueCode.InvalidSpreadsheetUrl);
        Assert.Empty(_client.ReceivedCalls());
    }

    [Theory]
    [InlineData("", "Test User A")]
    [InlineData("https://docs.google.com/spreadsheets/d/FAKE-id_123/edit", " ")]
    public async Task PrecheckAsync_NotConfigured_NoSheetAccess(string url, string person)
    {
        var result = await _writer.PrecheckAsync(_dec03, _settings with { SpreadsheetUrl = url, PersonName = person }, Ct);

        AssertSingleIssue(result, PrecheckIssueCode.SheetNotConfigured);
        Assert.Empty(_client.ReceivedCalls());
    }

    [Theory]
    [InlineData("1B", 1, "yyyy-MM")]
    [InlineData("B", 0, "yyyy-MM")]
    [InlineData("B", 1, "")]
    public async Task PrecheckAsync_InvalidLayoutSettings_SheetNotConfigured(string nameColumn, int headerRow, string tabFormat)
    {
        var result = await _writer.PrecheckAsync(
            _dec03, _settings with { NameColumn = nameColumn, HeaderRow = headerRow, TabNameFormat = tabFormat }, Ct);

        AssertSingleIssue(result, PrecheckIssueCode.SheetNotConfigured);
        Assert.Empty(_client.ReceivedCalls());
    }

    [Fact]
    public async Task PrecheckAsync_CallerCancelled_Propagates()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        _client.GetTabTitlesAsync(default!, Ct).ReturnsForAnyArgs(Task.FromException<IReadOnlyList<string>>(new OperationCanceledException(cts.Token)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _writer.PrecheckAsync(_dec03, _settings, cts.Token));
    }

    [Fact]
    public async Task WriteAsync_CellFilledSinceCheck_DoesNotWrite()
    {
        var target = new SheetTarget(Id, "2026-12", "E3");
        _client.GetCellAsync(Id, "'2026-12'!E3", Arg.Any<CancellationToken>()).Returns("someone else");

        var result = await _writer.WriteAsync(target, "本日は\n#1", Ct);

        Assert.False(result.Success);
        var issue = Assert.Single(result.Issues);
        Assert.Equal((PrecheckIssueCode.SheetCellNotEmpty, "'2026-12'!E3"), (issue.Code, issue.CellAddress));
        await _client.DidNotReceiveWithAnyArgs().WriteEmptyCellAsync(default!, default!, default!, Ct);
    }

    [Fact]
    public async Task WriteAsync_EmptyCell_WritesExactText()
    {
        var target = new SheetTarget(Id, "2026-12", "E3");
        const string text = "本日の作業\n・#282511 対応\n・#300001 調査";

        var result = await _writer.WriteAsync(target, text, Ct);

        Assert.True(result.Success);
        Assert.Empty(result.Issues);
        await _client.Received(1).WriteEmptyCellAsync(Id, "'2026-12'!E3", text, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(SheetErrorKind.Forbidden, PrecheckIssueCode.GoogleForbidden)]
    [InlineData(SheetErrorKind.Network, PrecheckIssueCode.GoogleNetworkError)]
    public async Task WriteAsync_AccessErrorOnWrite_Mapped(SheetErrorKind kind, PrecheckIssueCode code)
    {
        _client.WriteEmptyCellAsync(default!, default!, default!, Ct).ReturnsForAnyArgs(Task.FromException(new SheetAccessException(kind, "x")));

        var result = await _writer.WriteAsync(new SheetTarget(Id, "2026-12", "E3"), "t", Ct);

        Assert.False(result.Success);
        Assert.Equal(code, Assert.Single(result.Issues).Code);
    }

    [Fact]
    public async Task WriteAsync_AccessErrorOnReRead_MappedAndNoWrite()
    {
        _client.GetCellAsync(default!, default!, Ct).ReturnsForAnyArgs(Task.FromException<string?>(new SheetAccessException(SheetErrorKind.Forbidden, "x")));

        var result = await _writer.WriteAsync(new SheetTarget(Id, "2026-12", "E3"), "t", Ct);

        Assert.Equal(PrecheckIssueCode.GoogleForbidden, Assert.Single(result.Issues).Code);
        await _client.DidNotReceiveWithAnyArgs().WriteEmptyCellAsync(default!, default!, default!, Ct);
    }

    private static PrecheckIssue AssertSingleIssue(SheetPrecheckResult result, PrecheckIssueCode code)
    {
        Assert.False(result.IsOk);
        Assert.Null(result.Target);
        var issue = Assert.Single(result.Issues);
        Assert.Equal(code, issue.Code);
        Assert.Equal(IssueTarget.Sheet, issue.Target);
        return issue;
    }

    private void Titles(params string[] titles) =>
        _client.GetTabTitlesAsync(default!, Ct).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<string>>(titles));

    private void Sheet(string[] header, params string[] nameColumn) =>
        _client.ReadRangesAsync(default!, default!, Ct).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<SheetValues>>(
        [
            new SheetValues("'2026-12'!A1:Z1", [header]),
            new SheetValues("'2026-12'!B1:B1000", [.. nameColumn.Select(n => (IReadOnlyList<string>)[n])]),
        ]));
}
