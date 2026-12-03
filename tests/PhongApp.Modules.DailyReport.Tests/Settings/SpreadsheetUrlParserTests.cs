using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Tests.Settings;

public sealed class SpreadsheetUrlParserTests
{
    [Theory]
    [InlineData("https://docs.google.com/spreadsheets/d/FAKE-id_123/edit#gid=0", "FAKE-id_123")]
    [InlineData("https://docs.google.com/spreadsheets/d/FAKE-id_123", "FAKE-id_123")]
    [InlineData("  https://docs.google.com/spreadsheets/u/0/d/FAKE-id_123/edit  ", "FAKE-id_123")]
    public void TryGetId_GoogleSheetsUrl_ReturnsId(string url, string expected)
    {
        Assert.True(SpreadsheetUrlParser.TryGetId(url, out var id));
        Assert.Equal(expected, id);
    }

    [Theory]
    [InlineData("https://example.com/x")]
    [InlineData("https://example.com/spreadsheets/d/FAKE-id_123/edit")]
    [InlineData("https://docs.google.com/document/d/FAKE-id_123/edit")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData(null)]
    public void TryGetId_NotASpreadsheetUrl_ReturnsFalse(string? url)
    {
        Assert.False(SpreadsheetUrlParser.TryGetId(url, out var id));
        Assert.Null(id);
    }
}
