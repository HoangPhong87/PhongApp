using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Tests.Settings;

public sealed class DailyReportSettingsValidatorTests
{
    private const string ValidUrl = "https://docs.google.com/spreadsheets/d/FAKE-id_123/edit";

    [Fact]
    public void Validate_Defaults_NoErrors() =>
        Assert.Empty(DailyReportSettingsValidator.Validate(new DailyReportSettings()));

    [Fact]
    public void Validate_ConfiguredSheet_NoErrors()
    {
        var settings = new DailyReportSettings { Sheet = new SheetSettings { SpreadsheetUrl = ValidUrl, PersonName = "{Họ tên}" } };

        Assert.Empty(DailyReportSettingsValidator.Validate(settings));
    }

    [Fact]
    public void Validate_InvalidUrl_OneErrorOnSpreadsheetUrl()
    {
        var settings = new DailyReportSettings { Sheet = new SheetSettings { SpreadsheetUrl = "abc", PersonName = "X" } };

        var error = Assert.Single(DailyReportSettingsValidator.Validate(settings));
        Assert.Equal("SpreadsheetUrl", error.Field);
    }

    [Fact]
    public void Validate_UrlWithoutPersonName_ErrorOnPersonName()
    {
        var settings = new DailyReportSettings { Sheet = new SheetSettings { SpreadsheetUrl = ValidUrl, PersonName = " " } };

        Assert.Equal("PersonName", Assert.Single(DailyReportSettingsValidator.Validate(settings)).Field);
    }

    [Fact]
    public void Validate_TemplateWithoutTickets_Error()
    {
        var error = Assert.Single(DailyReportSettingsValidator.Validate(new DailyReportSettings { Template = "no placeholder" }));

        Assert.Equal("Template", error.Field);
        Assert.Equal("Template phải chứa {tickets}", error.Message);
    }

    [Fact]
    public void Validate_TicketSentenceWithoutTicket_Error() =>
        Assert.Equal(
            "TicketSentenceTemplate",
            Assert.Single(DailyReportSettingsValidator.Validate(new DailyReportSettings { TicketSentenceTemplate = "を対応します。" })).Field);

    [Theory]
    [MemberData(nameof(InvalidTextSettings))]
    public void Validate_InvalidTextField_ErrorOnField(DailyReportSettings settings, string field) =>
        Assert.Equal(field, Assert.Single(DailyReportSettingsValidator.Validate(settings)).Field);

    public static TheoryData<DailyReportSettings, string> InvalidTextSettings() => new()
    {
        { new DailyReportSettings { ResearchSentenceTemplate = "を調査します。" }, "ResearchSentenceTemplate" },
        { new DailyReportSettings { TicketFormat = "＃" }, "TicketFormat" },
        { new DailyReportSettings { BugFormat = "" }, "BugFormat" },
    };

    [Fact]
    public void Defaults_MatchOldReportStyle()
    {
        var settings = new DailyReportSettings();

        Assert.Equal("{ticket} を対応します。", settings.TicketSentenceTemplate);
        Assert.Equal("{ticket} を調査します。", settings.ResearchSentenceTemplate);
        Assert.Equal("＃{value}", settings.TicketFormat);
        Assert.Equal("バーグ＃{value}", settings.BugFormat);
        Assert.Equal("", settings.FixedTaskLabel);
        Assert.Equal("Note", settings.Excel.NoteRowLabel);
    }

    [Theory]
    [MemberData(nameof(InvalidSheetSettings))]
    public void Validate_InvalidSheetField_ErrorOnField(SheetSettings sheet, string field) =>
        Assert.Equal(field, Assert.Single(DailyReportSettingsValidator.Validate(new DailyReportSettings { Sheet = sheet })).Field);

    public static TheoryData<SheetSettings, string> InvalidSheetSettings() => new()
    {
        { new SheetSettings { HeaderRow = 0 }, "HeaderRow" },
        { new SheetSettings { NameColumn = "1B" }, "NameColumn" },
        { new SheetSettings { DateHeaderFormat = "" }, "DateHeaderFormat" },
        { new SheetSettings { DateHeaderFormat = "%" }, "DateHeaderFormat" },
        { new SheetSettings { TabNameFormat = " " }, "TabNameFormat" },
    };

    [Theory]
    [MemberData(nameof(InvalidExcelSettings))]
    public void Validate_InvalidExcelField_ErrorOnField(ExcelSettings excel, string field) =>
        Assert.Equal(field, Assert.Single(DailyReportSettingsValidator.Validate(new DailyReportSettings { Excel = excel })).Field);

    public static TheoryData<ExcelSettings, string> InvalidExcelSettings() => new()
    {
        { new ExcelSettings { FileNamePattern = "" }, "FileNamePattern" },
        { new ExcelSettings { FileNamePattern = "report_{yyyyMM}.csv" }, "FileNamePattern" },
        { new ExcelSettings { FileNamePattern = "a/b_{yyyyMM}.xlsx" }, "FileNamePattern" },
        { new ExcelSettings { WorksheetName = "" }, "WorksheetName" },
        { new ExcelSettings { YearCell = "3A" }, "YearCell" },
        { new ExcelSettings { MonthCell = "" }, "MonthCell" },
        { new ExcelSettings { TaskStartRow = 0 }, "TaskStartRow" },
        { new ExcelSettings { TaskColumn = "B2" }, "TaskColumn" },
        { new ExcelSettings { ProjectColumn = "" }, "ProjectColumn" },
        { new ExcelSettings { FirstDayColumn = "?" }, "FirstDayColumn" },
        { new ExcelSettings { TotalRowLabel = " " }, "TotalRowLabel" },
        { new ExcelSettings { NoteRowLabel = "" }, "NoteRowLabel" },
    };

    [Fact]
    public void Validate_SeveralProblems_ReportsEach()
    {
        var settings = new DailyReportSettings
        {
            Template = "",
            Sheet = new SheetSettings { HeaderRow = 0, NameColumn = "" },
        };

        var fields = DailyReportSettingsValidator.Validate(settings).Select(e => e.Field).ToList();

        Assert.Equal(["Template", "HeaderRow", "NameColumn"], fields);
    }
}
