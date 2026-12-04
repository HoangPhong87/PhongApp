using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class CsvTableTests
{
    [Fact]
    public void Parse_SimpleRows_SplitsCells()
    {
        var rows = CsvTable.Parse("a,b,c\r\n1,2,3\r\n");

        Assert.Equal(2, rows.Count);
        Assert.Equal(["a", "b", "c"], rows[0]);
        Assert.Equal(["1", "2", "3"], rows[1]);
    }

    [Fact]
    public void Parse_QuotedCellWithNewlinesCommasAndQuotes_KeepsText()
    {
        var rows = CsvTable.Parse("x,\"line1\nline2, with \"\"quote\"\"\",y\n");

        Assert.Single(rows);
        Assert.Equal(["x", "line1\nline2, with \"quote\"", "y"], rows[0]);
    }

    [Fact]
    public void Parse_CrLfInsideQuotes_NormalizedToLf()
    {
        var rows = CsvTable.Parse("\"a\r\nb\"");

        Assert.Equal("a\nb", rows[0][0]);
    }

    [Fact]
    public void Parse_EmptyCellsAndNoTrailingNewline_Kept()
    {
        var rows = CsvTable.Parse(",,\nlast");

        Assert.Equal(["", "", ""], rows[0]);
        Assert.Equal(["last"], rows[1]);
    }

    [Fact]
    public void Parse_Empty_NoRows() =>
        Assert.Empty(CsvTable.Parse(""));

    [Fact]
    public void Parse_UnicodeText_Preserved()
    {
        var rows = CsvTable.Parse(" ,Name,12/04\n11,Giap,\"・当日の実績: テスト\n・課題: 無し\"");

        Assert.Equal("・当日の実績: テスト\n・課題: 無し", rows[1][2]);
        Assert.Equal(" ", rows[0][0]);
    }
}
