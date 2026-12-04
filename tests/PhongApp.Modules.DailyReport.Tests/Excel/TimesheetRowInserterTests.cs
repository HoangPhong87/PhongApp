using ClosedXML.Excel;
using PhongApp.Modules.DailyReport.Excel;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Tests.Excel.Fixtures;

namespace PhongApp.Modules.DailyReport.Tests.Excel;

public sealed class TimesheetRowInserterTests : IDisposable
{
    private static readonly ExcelSettings _settings = new()
    {
        WorksheetName = TimesheetFixtureBuilder.DefaultWorksheetName,
        DefaultProjectName = "ProjectX",
    };

    private readonly TempDir _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Insert_OneTicket_AboveTotalRow()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();
        var (sheet, layout) = Open(workbook);

        var result = TimesheetRowInserter.InsertTicketRows(sheet, layout, [new ReportEntry("#300001", 4m)], _settings);

        Assert.Equal([18], result.NewRowNumbers);
        Assert.Equal(19, result.NewTotalRow);
        Assert.Empty(result.Warnings);
        Assert.Equal("ProjectX", sheet.Cell("A18").GetString());
        Assert.Equal("#300001", sheet.Cell("B18").GetString());
        Assert.True(sheet.Cell("E18").IsEmpty());
        Assert.Equal("Tổng thời gian", sheet.Cell("B19").GetString());
    }

    [Fact]
    public void Insert_OneTicket_ExtendsEverySumAndShiftsMonthTotal()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();
        var (sheet, layout) = Open(workbook);

        TimesheetRowInserter.InsertTicketRows(sheet, layout, [new ReportEntry("#300001", 4m)], _settings);

        Assert.Equal("SUM(C10:C18)", sheet.Cell("C19").FormulaA1);
        Assert.Equal("SUM(E10:E18)", sheet.Cell("E19").FormulaA1);
        Assert.Equal("SUM(AG10:AG18)", sheet.Cell("AG19").FormulaA1);
        Assert.Equal("SUM(C19:AG19)", sheet.Cell("AA3").FormulaA1);
    }

    [Fact]
    public void Insert_ThreeTickets_RowsAndSums()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();
        var (sheet, layout) = Open(workbook);

        var result = TimesheetRowInserter.InsertTicketRows(
            sheet, layout, [new("#300001", 1m), new("#300002", 1m), new("#300003", 1m)], _settings);

        Assert.Equal([18, 19, 20], result.NewRowNumbers);
        Assert.Equal(21, result.NewTotalRow);
        Assert.Equal(["#300001", "#300002", "#300003"], result.NewRowNumbers.Select(r => sheet.Cell(r, 2).GetString()));
        Assert.Equal("SUM(C10:C20)", sheet.Cell("C21").FormulaA1);
        Assert.Equal("SUM(AG10:AG20)", sheet.Cell("AG21").FormulaA1);
        Assert.Equal("SUM(C21:AG21)", sheet.Cell("AA3").FormulaA1);
        Assert.Equal("Note", sheet.Cell("B22").GetString());
    }

    [Fact]
    public void Insert_CopiesStyleFromLastTaskRow()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();
        var (sheet, layout) = Open(workbook);
        sheet.Cell("E17").Style.Font.Bold = true;
        sheet.Cell("E17").Style.Fill.BackgroundColor = XLColor.LightYellow;

        TimesheetRowInserter.InsertTicketRows(sheet, layout, [new ReportEntry("#300001", 4m)], _settings);

        var copied = sheet.Cell("E18").Style;
        var source = sheet.Cell("E17").Style;
        Assert.Equal("h:mm", copied.NumberFormat.Format);
        Assert.Equal(source.Border.TopBorder, copied.Border.TopBorder);
        Assert.Equal(XLBorderStyleValues.Thin, copied.Border.BottomBorder);
        Assert.True(copied.Font.Bold);
        Assert.Equal(source.Font.FontName, copied.Font.FontName);
        Assert.Equal(XLColor.LightYellow, copied.Fill.BackgroundColor);
    }

    [Fact]
    public void Insert_ThenRecalculate_TotalIncludesNewRow()
    {
        using var workbook = new TimesheetFixtureBuilder().WithHours("E11", 2m).Build();
        var (sheet, layout) = Open(workbook);

        var result = TimesheetRowInserter.InsertTicketRows(sheet, layout, [new ReportEntry("#300001", 4m)], _settings);
        sheet.Cell(result.NewRowNumbers[0], 5).Value = 4.0 / 24.0;
        workbook.RecalculateAllFormulas();

        Assert.Equal(6.0 / 24.0, sheet.Cell("E19").Value.GetUnifiedNumber(), 9);
    }

    [Fact]
    public void Insert_NonSumFormula_LeftUntouchedWithWarning()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();
        var (sheet, layout) = Open(workbook);
        sheet.Cell("C18").FormulaA1 = "C10+C11";

        var result = TimesheetRowInserter.InsertTicketRows(sheet, layout, [new ReportEntry("#300001", 4m)], _settings);

        Assert.Equal("C10+C11", sheet.Cell("C19").FormulaA1);
        Assert.Equal(["C19"], result.Warnings);
        Assert.Equal("SUM(D10:D18)", sheet.Cell("D19").FormulaA1);
    }

    [Fact]
    public void Insert_KeepsDataValidationOnNewRow()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();
        var (sheet, layout) = Open(workbook);

        TimesheetRowInserter.InsertTicketRows(sheet, layout, [new ReportEntry("#300001", 4m), new ReportEntry("#300002", 1m)], _settings);

        Assert.True(sheet.Cell("E18").HasDataValidation);
        Assert.True(sheet.Cell("AG19").HasDataValidation);
        Assert.True(sheet.Cell("E11").HasDataValidation);
        Assert.False(sheet.Cell("E20").HasDataValidation);
    }

    [Fact]
    public void Insert_SavedAndReopened_FormulasAndValuesPersist()
    {
        var path = _temp.Combine("t.xlsx");
        using (var workbook = new TimesheetFixtureBuilder().Build())
        {
            var (sheet, layout) = Open(workbook);
            TimesheetRowInserter.InsertTicketRows(sheet, layout, [new ReportEntry("#300001", 4m)], _settings);
            workbook.SaveAs(path);
        }

        using var reopened = new XLWorkbook(path);
        var ws = reopened.Worksheet(TimesheetFixtureBuilder.DefaultWorksheetName);
        Assert.Equal("#300001", ws.Cell("B18").GetString());
        Assert.Equal("SUM(C10:C18)", ws.Cell("C19").FormulaA1);
        Assert.Equal("Tổng thời gian", ws.Cell("B19").GetString());
    }

    [Fact]
    public void Insert_NoProjectName_LeavesProjectCellEmpty()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();
        var (sheet, layout) = Open(workbook);

        TimesheetRowInserter.InsertTicketRows(sheet, layout, [new ReportEntry("#300001", 4m)], _settings with { DefaultProjectName = " " });

        Assert.True(sheet.Cell("A18").IsEmpty());
    }

    [Fact]
    public void Insert_NoRows_NothingChanges()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();
        var (sheet, layout) = Open(workbook);

        var result = TimesheetRowInserter.InsertTicketRows(sheet, layout, [], _settings);

        Assert.Empty(result.NewRowNumbers);
        Assert.Equal(18, result.NewTotalRow);
        Assert.Equal("Tổng thời gian", sheet.Cell("B18").GetString());
        Assert.Equal("SUM(C10:C17)", sheet.Cell("C18").FormulaA1);
    }

    private static (IXLWorksheet Sheet, TimesheetLayout Layout) Open(XLWorkbook workbook)
    {
        var layout = TimesheetLayoutReader.Read(workbook, _settings).Layout!;
        return (workbook.Worksheet(layout.WorksheetName), layout);
    }
}
