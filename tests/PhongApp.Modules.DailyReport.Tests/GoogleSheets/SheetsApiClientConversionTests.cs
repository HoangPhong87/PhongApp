using Google.Apis.Sheets.v4.Data;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class SheetsApiClientConversionTests
{
    [Fact]
    public void ToSheetValues_NullValues_EmptyRows()
    {
        var values = SheetsApiClient.ToSheetValues(new ValueRange { Range = "'2026-11'!A1:C1", Values = null });

        Assert.Equal("'2026-11'!A1:C1", values.Range);
        Assert.Empty(values.Rows);
    }

    [Fact]
    public void ToSheetValues_MixedCells_AllStrings()
    {
        var range = new ValueRange
        {
            Range = "'2026-11'!A1:C2",
            Values = [["Tên", null!, 42], [1.5, true], null!],
        };

        var values = SheetsApiClient.ToSheetValues(range);

        Assert.Equal(3, values.Rows.Count);
        Assert.Equal(["Tên", "", "42"], values.Rows[0]);
        Assert.Equal(["1.5", "True"], values.Rows[1]);
        Assert.Empty(values.Rows[2]);
    }

    [Fact]
    public void ToSheetValues_NullRange_EmptyString() =>
        Assert.Equal("", SheetsApiClient.ToSheetValues(new ValueRange()).Range);

    [Fact]
    public async Task Calls_NotSignedIn_ThrowSheetsApiExceptionUnchanged()
    {
        var auth = Substitute.For<IGoogleAuthService>();
        var notSignedIn = new SheetsApiException(SheetsApiErrorKind.NotSignedIn, "no token");
        auth.CreateSheetsServiceAsync(Arg.Any<CancellationToken>()).ThrowsAsync(notSignedIn);
        var client = new SheetsApiClient(auth);
        var ct = TestContext.Current.CancellationToken;

        Assert.Same(notSignedIn, await Assert.ThrowsAsync<SheetsApiException>(() => client.GetSheetTitlesAsync("id", ct)));
        Assert.Same(notSignedIn, await Assert.ThrowsAsync<SheetsApiException>(() => client.BatchGetFormattedAsync("id", ["A1"], ct)));
        Assert.Same(notSignedIn, await Assert.ThrowsAsync<SheetsApiException>(() => client.GetCellAsync("id", "A1", ct)));
        Assert.Same(notSignedIn, await Assert.ThrowsAsync<SheetsApiException>(() => client.UpdateCellRawAsync("id", "A1", "x", ct)));
    }

    [Fact]
    public async Task Calls_OtherFailure_MappedToSheetsApiException()
    {
        var auth = Substitute.For<IGoogleAuthService>();
        auth.CreateSheetsServiceAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var client = new SheetsApiClient(auth);

        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => client.GetSheetTitlesAsync("id", TestContext.Current.CancellationToken));

        Assert.Equal(SheetsApiErrorKind.Network, ex.Kind);
    }

    [Fact]
    public async Task Calls_CallerCancelled_RethrowsOperationCanceled()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var auth = Substitute.For<IGoogleAuthService>();
        auth.CreateSheetsServiceAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new OperationCanceledException(cts.Token));
        var client = new SheetsApiClient(auth);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetCellAsync("id", "A1", cts.Token));
    }

    [Fact]
    public async Task Calls_InvalidArguments_ThrowArgumentException()
    {
        var client = new SheetsApiClient(Substitute.For<IGoogleAuthService>());
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAnyAsync<ArgumentException>(() => client.GetSheetTitlesAsync(" ", ct));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => client.BatchGetFormattedAsync("id", null!, ct));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => client.GetCellAsync("id", "", ct));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => client.UpdateCellRawAsync("id", "A1", null!, ct));
    }
}
