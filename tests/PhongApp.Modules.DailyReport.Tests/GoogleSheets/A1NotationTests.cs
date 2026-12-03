using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class A1NotationTests
{
    [Theory]
    [InlineData(1, "A")]
    [InlineData(26, "Z")]
    [InlineData(27, "AA")]
    [InlineData(52, "AZ")]
    [InlineData(703, "AAA")]
    [InlineData(16384, "XFD")]
    public void ColumnLetter_Index_ReturnsLetters(int index, string expected) =>
        Assert.Equal(expected, A1Notation.ColumnLetter(index));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ColumnLetter_NonPositive_Throws(int index) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => A1Notation.ColumnLetter(index));

    [Theory]
    [InlineData("A", 1)]
    [InlineData("AD", 30)]
    [InlineData("ad", 30)]
    [InlineData("AAA", 703)]
    public void ColumnIndex_Letters_ReturnsIndex(string letters, int expected) =>
        Assert.Equal(expected, A1Notation.ColumnIndex(letters));

    [Theory]
    [InlineData("1B")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("A1")]
    [InlineData("ZZZZ")]
    public void TryColumnIndex_Invalid_ReturnsFalse(string letters)
    {
        Assert.False(A1Notation.TryColumnIndex(letters, out _));
        Assert.Throws<ArgumentException>(() => A1Notation.ColumnIndex(letters));
    }

    [Fact]
    public void TryColumnIndex_Null_ReturnsFalse() => Assert.False(A1Notation.TryColumnIndex(null, out _));

    [Theory]
    [InlineData("2026-12", "'2026-12'")]
    [InlineData("It's", "'It''s'")]
    public void QuoteTab_EscapesQuotes(string tab, string expected) =>
        Assert.Equal(expected, A1Notation.QuoteTab(tab));

    [Fact]
    public void Cell_ColumnAndRow_ReturnsA1() => Assert.Equal("E3", A1Notation.Cell(5, 3));

    [Fact]
    public void Cell_RowZero_Throws() => Assert.Throws<ArgumentOutOfRangeException>(() => A1Notation.Cell(1, 0));

    [Theory]
    [InlineData("A3", 1, 3)]
    [InlineData("aa10", 27, 10)]
    public void TryParseCell_Valid_ReturnsColumnAndRow(string cell, int column, int row)
    {
        Assert.True(A1Notation.TryParseCell(cell, out var c, out var r));
        Assert.Equal((column, row), (c, r));
    }

    [Theory]
    [InlineData("3A")]
    [InlineData("A0")]
    [InlineData("A")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParseCell_Invalid_ReturnsFalse(string? cell) =>
        Assert.False(A1Notation.TryParseCell(cell, out _, out _));

    [Fact]
    public void SheetTarget_RangeA1_QuotesTab() =>
        Assert.Equal("'2026-12'!F7", new Models.SheetTarget("FAKE-id", "2026-12", "F7").RangeA1);
}
