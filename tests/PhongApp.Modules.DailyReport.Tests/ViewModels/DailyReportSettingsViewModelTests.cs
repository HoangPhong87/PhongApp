using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.ViewModels;
using PhongApp.Modules.DailyReport.Views;

namespace PhongApp.Modules.DailyReport.Tests.ViewModels;

public sealed class DailyReportSettingsViewModelTests
{
    private const string ValidUrl = "https://docs.google.com/spreadsheets/d/FAKE_SHEET_ID_0001/edit";

    private readonly IDailyReportSettingsAccessor _settings = Substitute.For<IDailyReportSettingsAccessor>();
    private readonly IFileDialogService _dialogs = Substitute.For<IFileDialogService>();
    private readonly IReportPopupLauncher _launcher = Substitute.For<IReportPopupLauncher>();
    private readonly IUserNotifier _notifier = Substitute.For<IUserNotifier>();
    private readonly DailyReportSettings _stored = new()
    {
        ReminderTime = new TimeOnly(18, 15),
        Sheet = new SheetSettings { SpreadsheetUrl = ValidUrl, PersonName = "{Họ tên}", HeaderRow = 1, NameColumn = "B" },
        Excel = new ExcelSettings
        {
            Folder = @"X:\Reports\{yyyy}",
            TemplateFilePath = @"X:\Reports\template.xlsx",
            DefaultProjectName = "{Tên dự án}",
            WorksheetName = "Sheet A",
        },
    };

    private readonly DailyReportSettingsViewModel _vm;

    public DailyReportSettingsViewModelTests()
    {
        _settings.Load().Returns(_stored);
        _vm = new DailyReportSettingsViewModel(_settings, new ReportFormatter(), _dialogs, _launcher, _notifier);
    }

    [Fact]
    public void Load_MirrorsStoredSettings()
    {
        _vm.LoadCommand.Execute(null);

        Assert.Equal(ValidUrl, _vm.SpreadsheetUrl);
        Assert.Equal("{Họ tên}", _vm.PersonName);
        Assert.Equal("yyyy-MM", _vm.TabNameFormat);
        Assert.Equal("1", _vm.HeaderRowText);
        Assert.Equal("B", _vm.NameColumn);
        Assert.Equal("MM/dd", _vm.DateHeaderFormat);
        Assert.Equal(DailyReportSettings.DefaultTemplate, _vm.Template);
        Assert.Equal(DailyReportSettings.DefaultTicketSentenceTemplate, _vm.TicketSentenceTemplate);
        Assert.Equal(@"X:\Reports\{yyyy}", _vm.ExcelFolder);
        Assert.Equal("作業報告書_{yyyyMM}.xlsx", _vm.FileNamePattern);
        Assert.Equal(@"X:\Reports\template.xlsx", _vm.TemplateFilePath);
        Assert.Equal("{Tên dự án}", _vm.DefaultProjectName);
        Assert.Equal(DailyReportSettings.DefaultResearchSentenceTemplate, _vm.ResearchSentenceTemplate);
        Assert.Equal("＃{value}", _vm.TicketFormat);
        Assert.Equal("バーグ＃{value}", _vm.BugFormat);
        Assert.Equal("", _vm.FixedTaskLabel);
        Assert.Equal("Note", _vm.NoteRowLabel);
        Assert.Empty(_vm.Errors);
    }

    [Fact]
    public void Save_NewReportFields_StoredTrimmed()
    {
        _vm.LoadCommand.Execute(null);
        _vm.FixedTaskLabel = " {Việc cố định} ";
        _vm.ResearchSentenceTemplate = "{ticket} 調査";
        _vm.TicketFormat = " #{value} ";
        _vm.BugFormat = "Bug {value}";
        _vm.NoteRowLabel = " Ghi chú ";

        _vm.SaveCommand.Execute(null);

        _settings.Received(1).Save(Arg.Is<DailyReportSettings>(s =>
            s.FixedTaskLabel == "{Việc cố định}"
            && s.ResearchSentenceTemplate == "{ticket} 調査"
            && s.TicketFormat == "#{value}"
            && s.BugFormat == "Bug {value}"
            && s.Excel.NoteRowLabel == "Ghi chú"));
    }

    [Fact]
    public void FixedTaskLabel_Set_PreviewStartsWithFixedLine()
    {
        _vm.LoadCommand.Execute(null);

        _vm.FixedTaskLabel = "{Việc cố định}";

        Assert.Contains("・当日の実績:\n　　　　{Việc cố định} を対応します。\n", _vm.TemplatePreview, StringComparison.Ordinal);
    }

    [Fact]
    public void Save_BugFormatWithoutValue_ErrorAndNotSaved()
    {
        _vm.LoadCommand.Execute(null);
        _vm.BugFormat = "Bug";

        _vm.SaveCommand.Execute(null);

        Assert.Equal("BugFormat", Assert.Single(_vm.Errors).Field);
        _settings.DidNotReceiveWithAnyArgs().Save(default!);
    }

    [Fact]
    public void Load_DefaultTemplate_PreviewHasSampleTickets()
    {
        _vm.LoadCommand.Execute(null);

        Assert.Contains("＃100001, バーグ＃100002 を対応します。", _vm.TemplatePreview, StringComparison.Ordinal);
        Assert.Contains("＃100003 を調査します。", _vm.TemplatePreview, StringComparison.Ordinal);
    }

    [Fact]
    public void Save_InvalidUrl_ErrorAndNotSaved()
    {
        _vm.LoadCommand.Execute(null);
        _vm.SpreadsheetUrl = "abc";

        _vm.SaveCommand.Execute(null);

        Assert.Contains(_vm.Errors, e => e.Field == "SpreadsheetUrl");
        _settings.DidNotReceive().Save(Arg.Any<DailyReportSettings>());
        _notifier.DidNotReceive().ShowInfo(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public void Save_Valid_SavesChangedFieldsAndKeepsOthers()
    {
        _vm.LoadCommand.Execute(null);
        _vm.PersonName = "  Test User A ";
        _vm.ExcelFolder = @"Y:\Other";

        _vm.SaveCommand.Execute(null);

        _settings.Received(1).Save(Arg.Is<DailyReportSettings>(s =>
            s.Sheet.PersonName == "Test User A"
            && s.Excel.Folder == @"Y:\Other"
            && s.ReminderTime == new TimeOnly(18, 15)
            && s.Excel.WorksheetName == "Sheet A"
            && s.Sheet.SpreadsheetUrl == ValidUrl));
        Assert.Empty(_vm.Errors);
        _notifier.Received(1).ShowInfo("Cài đặt", "Đã lưu cài đặt");
    }

    [Fact]
    public void Save_UsesLatestStoredSettingsForUntouchedFields()
    {
        _vm.LoadCommand.Execute(null);
        _settings.Load().Returns(_stored with { ReminderTime = new TimeOnly(7, 0) });

        _vm.SaveCommand.Execute(null);

        _settings.Received(1).Save(Arg.Is<DailyReportSettings>(s => s.ReminderTime == new TimeOnly(7, 0)));
    }

    [Fact]
    public void Template_WithoutTickets_PreviewShowsErrorAndSaveBlocked()
    {
        _vm.LoadCommand.Execute(null);

        _vm.Template = "・当日の実績: なし";

        Assert.DoesNotContain("#100001", _vm.TemplatePreview, StringComparison.Ordinal);
        Assert.Contains("{tickets}", _vm.TemplatePreview, StringComparison.Ordinal);
        _vm.SaveCommand.Execute(null);
        Assert.Contains(_vm.Errors, e => e.Field == "Template");
        _settings.DidNotReceive().Save(Arg.Any<DailyReportSettings>());
    }

    [Fact]
    public void TicketSentence_Changed_PreviewUpdates()
    {
        _vm.LoadCommand.Execute(null);

        _vm.TicketSentenceTemplate = "{ticket} 対応済み";

        Assert.Contains("＃100001, バーグ＃100002 対応済み", _vm.TemplatePreview, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("1.5")]
    public void Save_InvalidHeaderRow_ErrorAndNotSaved(string text)
    {
        _vm.LoadCommand.Execute(null);
        _vm.HeaderRowText = text;

        _vm.SaveCommand.Execute(null);

        Assert.Single(_vm.Errors, e => e.Field == "HeaderRow");
        _settings.DidNotReceive().Save(Arg.Any<DailyReportSettings>());
    }

    [Fact]
    public void Save_HeaderRowWithSpaces_Parsed()
    {
        _vm.LoadCommand.Execute(null);
        _vm.HeaderRowText = " 3 ";

        _vm.SaveCommand.Execute(null);

        _settings.Received(1).Save(Arg.Is<DailyReportSettings>(s => s.Sheet.HeaderRow == 3));
    }

    [Fact]
    public void Save_AfterFixingErrors_ClearsErrors()
    {
        _vm.LoadCommand.Execute(null);
        _vm.SpreadsheetUrl = "abc";
        _vm.SaveCommand.Execute(null);
        Assert.NotEmpty(_vm.Errors);

        _vm.SpreadsheetUrl = ValidUrl;
        _vm.SaveCommand.Execute(null);

        Assert.Empty(_vm.Errors);
    }

    [Fact]
    public void Save_StoreThrowsIOException_ShowsErrorInsteadOfCrashing()
    {
        _vm.LoadCommand.Execute(null);
        _settings.When(s => s.Save(Arg.Any<DailyReportSettings>())).Throw(new IOException("disk full"));

        _vm.SaveCommand.Execute(null);

        _notifier.Received(1).ShowError("Cài đặt", Arg.Is<string>(m => m.Contains("disk full", StringComparison.Ordinal)));
        _notifier.DidNotReceive().ShowInfo(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public void PickExcelFolder_Chosen_SetsFolder()
    {
        _vm.LoadCommand.Execute(null);
        _dialogs.PickFolder(Arg.Any<string?>()).Returns(@"X:\R");

        _vm.PickExcelFolderCommand.Execute(null);

        Assert.Equal(@"X:\R", _vm.ExcelFolder);
    }

    [Fact]
    public void PickExcelFolder_Cancelled_Unchanged()
    {
        _vm.LoadCommand.Execute(null);
        _dialogs.PickFolder(Arg.Any<string?>()).Returns((string?)null);

        _vm.PickExcelFolderCommand.Execute(null);

        Assert.Equal(@"X:\Reports\{yyyy}", _vm.ExcelFolder);
    }

    [Fact]
    public void PickTemplateFile_Chosen_SetsPath()
    {
        _vm.LoadCommand.Execute(null);
        _dialogs.PickFile(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"X:\R\template.xlsx");

        _vm.PickTemplateFileCommand.Execute(null);

        Assert.Equal(@"X:\R\template.xlsx", _vm.TemplateFilePath);
        _dialogs.Received(1).PickFile(Arg.Is<string>(f => f.Contains("*.xlsx", StringComparison.Ordinal)), @"X:\Reports\template.xlsx");
    }

    [Fact]
    public void PickTemplateFile_Cancelled_Unchanged()
    {
        _vm.LoadCommand.Execute(null);
        _dialogs.PickFile(Arg.Any<string>(), Arg.Any<string?>()).Returns((string?)null);

        _vm.PickTemplateFileCommand.Execute(null);

        Assert.Equal(@"X:\Reports\template.xlsx", _vm.TemplateFilePath);
    }

    [Fact]
    public void Pickers_EmptyCurrentValue_PassNullAsInitial()
    {
        _settings.Load().Returns(new DailyReportSettings());
        _vm.LoadCommand.Execute(null);

        _vm.PickExcelFolderCommand.Execute(null);
        _vm.PickTemplateFileCommand.Execute(null);

        _dialogs.Received(1).PickFolder(null);
        _dialogs.Received(1).PickFile(Arg.Any<string>(), Arg.Is<string?>(p => p == null));
    }

    [Fact]
    public void OpenReportPopup_ShowsPopup()
    {
        _vm.OpenReportPopupCommand.Execute(null);

        _launcher.Received(1).ShowForToday();
    }
}
