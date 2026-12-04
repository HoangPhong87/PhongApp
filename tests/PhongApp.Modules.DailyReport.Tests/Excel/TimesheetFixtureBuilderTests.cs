using ClosedXML.Excel;
using PhongApp.Modules.DailyReport.Tests.Excel.Fixtures;

namespace PhongApp.Modules.DailyReport.Tests.Excel;

public sealed class TimesheetFixtureBuilderTests : IDisposable
{
    private readonly TempDir _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void SaveTo_Reopened_HasTemplateLayout()
    {
        var path = new TimesheetFixtureBuilder().WithHours("E11", 2m).SaveTo(_temp.Combine("t.xlsx"));

        using var workbook = new XLWorkbook(path);
        var ws = workbook.Worksheet(TimesheetFixtureBuilder.DefaultWorksheetName);
        Assert.Equal(2026, ws.Cell("A3").GetValue<int>());
        Assert.Equal(11, ws.Cell("B3").GetValue<int>());
        Assert.Equal("Tổng thời gian", ws.Cell("B18").GetString());
        Assert.Equal("SUM(C10:C17)", ws.Cell("C18").FormulaA1);
        Assert.Equal("SUM(AG10:AG17)", ws.Cell("AG18").FormulaA1);
        Assert.Equal("SUM(C18:AG18)", ws.Cell("AA3").FormulaA1);
        Assert.Equal("DATE(A3,B3,1)", ws.Cell("C7").FormulaA1);
        Assert.Equal("C7+1", ws.Cell("D7").FormulaA1);
        Assert.Equal("h:mm", ws.Cell("E11").Style.NumberFormat.Format);
        // Reopened h:mm cells come back as TimeSpan; GetUnifiedNumber gives the serial value (days).
        Assert.Equal(2.0 / 24.0, ws.Cell("E11").Value.GetUnifiedNumber(), 10);
        Assert.Equal("#282511", ws.Cell("B11").GetString());
        Assert.True(ws.Cell("B9").IsEmpty());
        Assert.Equal("Note", ws.Cell("B19").GetString());
    }

    [Fact]
    public void Options_ChangeLayout()
    {
        using var workbook = new TimesheetFixtureBuilder()
            .WithWorksheetName("Other")
            .WithTicket(15, "#300000")
            .WithTotalLabelInColumn("A")
            .WithMonth(2027, 1)
            .Build();

        var ws = workbook.Worksheet("Other");
        Assert.Equal("#300000", ws.Cell("B15").GetString());
        Assert.Equal("Tổng thời gian", ws.Cell("A18").GetString());
        Assert.True(ws.Cell("B18").IsEmpty());
        Assert.Equal(2027, ws.Cell("A3").GetValue<int>());
    }

    [Fact]
    public void WithoutTotalRow_NoLabelOrFormulas()
    {
        using var workbook = new TimesheetFixtureBuilder().WithoutTotalRow().Build();

        var ws = workbook.Worksheet(TimesheetFixtureBuilder.DefaultWorksheetName);
        Assert.True(ws.Cell("B18").IsEmpty());
        Assert.False(ws.Cell("C18").HasFormula);
    }
}
