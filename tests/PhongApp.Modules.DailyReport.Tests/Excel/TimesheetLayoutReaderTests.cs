using ClosedXML.Excel;
using PhongApp.Modules.DailyReport.Excel;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Tests.Excel.Fixtures;

namespace PhongApp.Modules.DailyReport.Tests.Excel;

public sealed class TimesheetLayoutReaderTests
{
    private static readonly ExcelSettings _settings = new() { WorksheetName = TimesheetFixtureBuilder.DefaultWorksheetName };

    [Fact]
    public void Read_DefaultFixture_FindsLayout()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();

        var result = TimesheetLayoutReader.Read(workbook, _settings);

        Assert.Null(result.Issue);
        var layout = Assert.IsType<TimesheetLayout>(result.Layout);
        Assert.Equal(TimesheetFixtureBuilder.DefaultWorksheetName, layout.WorksheetName);
        Assert.Equal(18, layout.TotalRow);
        Assert.Equal(9, layout.TaskStartRow);
        Assert.Equal(3, layout.FirstDayColumn);
    }

    [Fact]
    public void Read_DefaultFixture_MapsTaskRowsByMatchKey()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();

        var layout = TimesheetLayoutReader.Read(workbook, _settings).Layout!;

        Assert.Equal(11, layout.TaskRowsByKey[TicketNormalizer.ToMatchKey("#282511")]);
        Assert.Equal(10, layout.TaskRowsByKey[TicketNormalizer.ToMatchKey("#289126")]);
        Assert.Equal(12, layout.TaskRowsByKey[TicketNormalizer.ToMatchKey("security")]);
        Assert.Equal(11, layout.TaskRowsByKey[TicketNormalizer.ToMatchKey("＃２８２５１１")]);
        Assert.Equal(5, layout.TaskRowsByKey.Count);
        Assert.DoesNotContain(9, layout.TaskRowsByKey.Values);
        Assert.DoesNotContain(15, layout.TaskRowsByKey.Values);
        Assert.DoesNotContain(17, layout.TaskRowsByKey.Values);
    }

    [Fact]
    public void Read_TicketCellWithSpaces_KeyTrimmed()
    {
        using var workbook = new TimesheetFixtureBuilder().WithTicket(15, "  #300001  ").Build();

        var layout = TimesheetLayoutReader.Read(workbook, _settings).Layout!;

        Assert.Equal(15, layout.TaskRowsByKey[TicketNormalizer.ToMatchKey("#300001")]);
    }

    [Fact]
    public void Read_LabelInProjectColumn_Found()
    {
        using var workbook = new TimesheetFixtureBuilder().WithTotalLabelInColumn("A").Build();

        Assert.Equal(18, TimesheetLayoutReader.Read(workbook, _settings).Layout!.TotalRow);
    }

    [Fact]
    public void Read_LabelWithSurroundingSpaces_Found()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();
        workbook.Worksheet(1).Cell("B18").Value = "  Tổng thời gian ";

        Assert.Equal(18, TimesheetLayoutReader.Read(workbook, _settings).Layout!.TotalRow);
    }

    [Fact]
    public void Read_LabelDecomposedUnicode_Found()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();
        workbook.Worksheet(1).Cell("B18").Value = "Tổng thời gian".Normalize(System.Text.NormalizationForm.FormD);

        Assert.Equal(18, TimesheetLayoutReader.Read(workbook, _settings).Layout!.TotalRow);
    }

    [Fact]
    public void Read_NoTotalRow_TotalRowNotFoundIssue()
    {
        using var workbook = new TimesheetFixtureBuilder().WithoutTotalRow().Build();

        var result = TimesheetLayoutReader.Read(workbook, _settings);

        Assert.Null(result.Layout);
        var issue = Assert.IsType<PrecheckIssue>(result.Issue);
        Assert.Equal(PrecheckIssueCode.TotalRowNotFound, issue.Code);
        Assert.Equal(IssueTarget.Excel, issue.Target);
        Assert.Equal("File Excel không đúng cấu trúc: không tìm thấy dòng 'Tổng thời gian'", issue.Message);
    }

    [Fact]
    public void Read_NoWorksheet_WorksheetNotFoundIssue()
    {
        using var workbook = new XLWorkbook();
        workbook.AddWorksheet("Sheet1");

        var result = TimesheetLayoutReader.Read(workbook, _settings);

        Assert.Null(result.Layout);
        Assert.Equal(PrecheckIssueCode.WorksheetNotFound, result.Issue!.Code);
        Assert.Equal(IssueTarget.Excel, result.Issue.Target);
        Assert.Contains(TimesheetFixtureBuilder.DefaultWorksheetName, result.Issue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Read_EmptyWorksheet_TotalRowNotFound()
    {
        using var workbook = new XLWorkbook();
        workbook.AddWorksheet(TimesheetFixtureBuilder.DefaultWorksheetName);

        Assert.Equal(PrecheckIssueCode.TotalRowNotFound, TimesheetLayoutReader.Read(workbook, _settings).Issue!.Code);
    }

    [Fact]
    public void Read_DuplicateTicket_FirstRowWins()
    {
        using var workbook = new TimesheetFixtureBuilder().WithTicket(14, "#282511").Build();

        var layout = TimesheetLayoutReader.Read(workbook, _settings).Layout!;

        Assert.Equal(11, layout.TaskRowsByKey[TicketNormalizer.ToMatchKey("#282511")]);
    }

    [Fact]
    public void Read_CustomColumnsAndStartRow_Respected()
    {
        using var workbook = new TimesheetFixtureBuilder().Build();
        var settings = _settings with { TaskStartRow = 11, FirstDayColumn = "D" };

        var layout = TimesheetLayoutReader.Read(workbook, settings).Layout!;

        Assert.Equal(11, layout.TaskStartRow);
        Assert.Equal(4, layout.FirstDayColumn);
        Assert.False(layout.TaskRowsByKey.ContainsKey(TicketNormalizer.ToMatchKey("#289126")));
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(3, 5)]
    [InlineData(31, 33)]
    public void DayColumn_OffsetsFromFirstDayColumn(int day, int expected)
    {
        var layout = new TimesheetLayout("S", 9, 18, 3, new Dictionary<string, int>());

        Assert.Equal(expected, layout.DayColumn(day));
    }
}
