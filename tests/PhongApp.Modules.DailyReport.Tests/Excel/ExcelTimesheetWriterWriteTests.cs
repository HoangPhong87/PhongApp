using System.Security.Cryptography;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PhongApp.Core.Settings;
using PhongApp.Core.Time;
using PhongApp.Modules.DailyReport.Excel;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Tests.Excel.Fixtures;

namespace PhongApp.Modules.DailyReport.Tests.Excel;

public sealed class ExcelTimesheetWriterWriteTests : IDisposable
{
    private static readonly DateOnly _nov03 = new(2026, 11, 3);

    private readonly TempDir _temp = new();
    private readonly ExcelTimesheetWriter _writer;
    private readonly ExcelSettings _settings;

    public ExcelTimesheetWriterWriteTests()
    {
        var paths = Substitute.For<IAppPaths>();
        paths.BackupsDir.Returns(_temp.Combine("backups"));
        var clock = Substitute.For<IClock>();
        clock.Now.Returns(new DateTime(2026, 11, 3, 17, 31, 2));
        _writer = new ExcelTimesheetWriter(new ExcelFileLocator(), new ExcelBackupService(paths, clock), NullLogger<ExcelTimesheetWriter>.Instance);
        _settings = new ExcelSettings
        {
            Folder = _temp.Combine("{yyyy}"),
            FileNamePattern = "作業報告書_{yyyyMM}_X.xlsx",
            TemplateFilePath = _temp.Combine("template.xlsx"),
            DefaultProjectName = "ProjectX",
            WorksheetName = TimesheetFixtureBuilder.DefaultWorksheetName,
        };
    }

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Write_ExistingTicket_WritesHoursAndBacksUp()
    {
        var path = SaveMonthFile(new TimesheetFixtureBuilder(), _nov03);
        var plan = PlanFor(_nov03, ("#282511", 4m));

        var result = _writer.Write(plan, _settings);

        Assert.True(result.Success);
        Assert.Empty(result.Issues);
        Assert.True(File.Exists(result.BackupPath));
        using var workbook = new XLWorkbook(path);
        var cell = Sheet(workbook).Cell("E11");
        Assert.Equal(4.0 / 24.0, cell.Value.GetUnifiedNumber(), 9);
        Assert.Equal("h:mm", cell.Style.NumberFormat.Format);
    }

    [Fact]
    public void Write_ExistingAndNewTicket_InsertsRowAndExtendsSum()
    {
        var path = SaveMonthFile(new TimesheetFixtureBuilder(), _nov03);
        var plan = PlanFor(_nov03, ("#282511", 4m), ("#300001", 4m));

        Assert.True(_writer.Write(plan, _settings).Success);

        using var workbook = new XLWorkbook(path);
        var sheet = Sheet(workbook);
        Assert.Equal(4.0 / 24.0, sheet.Cell("E11").Value.GetUnifiedNumber(), 9);
        Assert.Equal("#300001", sheet.Cell("B18").GetString());
        Assert.Equal("ProjectX", sheet.Cell("A18").GetString());
        Assert.Equal(4.0 / 24.0, sheet.Cell("E18").Value.GetUnifiedNumber(), 9);
        Assert.Equal("h:mm", sheet.Cell("E18").Style.NumberFormat.Format);
        Assert.Equal("SUM(E10:E18)", sheet.Cell("E19").FormulaA1);
        Assert.Equal("Tổng thời gian", sheet.Cell("B19").GetString());
    }

    [Fact]
    public void Write_CreateFromTemplate_CreatesFileWithYearMonth()
    {
        new TimesheetFixtureBuilder().WithMonth(2000, 1).SaveTo(_settings.TemplateFilePath);
        var templateHash = Hash(_settings.TemplateFilePath);
        var plan = PlanFor(_nov03, ("#282511", 2.5m));
        Assert.True(plan.CreateFromTemplate);

        var result = _writer.Write(plan, _settings);

        Assert.True(result.Success);
        Assert.Null(result.BackupPath);
        var path = _temp.Combine("2026", "作業報告書_202611_X.xlsx");
        Assert.Equal(path, plan.FilePath);
        using var workbook = new XLWorkbook(path);
        var sheet = Sheet(workbook);
        Assert.Equal(2026, sheet.Cell("A3").GetValue<int>());
        Assert.Equal(11, sheet.Cell("B3").GetValue<int>());
        Assert.Equal(2.5 / 24.0, sheet.Cell("E11").Value.GetUnifiedNumber(), 9);
        Assert.Equal(templateHash, Hash(_settings.TemplateFilePath));
        Assert.Empty(Directory.GetFiles(_temp.Combine("2026"), "*.tmp*"));
    }

    [Theory]
    [InlineData(2026, 12, 31, "AG")]
    [InlineData(2027, 2, 28, "AD")]
    public void Write_DayColumn_FollowsDayOfMonth(int year, int month, int day, string column)
    {
        var date = new DateOnly(year, month, day);
        var path = SaveMonthFile(new TimesheetFixtureBuilder().WithMonth(year, month), date);

        Assert.True(_writer.Write(PlanFor(date, ("#282511", 1m)), _settings).Success);

        using var workbook = new XLWorkbook(path);
        Assert.Equal(1.0 / 24.0, Sheet(workbook).Cell($"{column}11").Value.GetUnifiedNumber(), 9);
    }

    [Fact]
    public void Write_FileLockedAfterPrecheck_FailsWithoutChanges()
    {
        var path = SaveMonthFile(new TimesheetFixtureBuilder(), _nov03);
        var plan = PlanFor(_nov03, ("#282511", 4m));
        var before = Hash(path);

        ExcelWriteResult result;
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            result = _writer.Write(plan, _settings);
        }

        Assert.False(result.Success);
        Assert.Equal(PrecheckIssueCode.ExcelFileLocked, Assert.Single(result.Issues).Code);
        Assert.Equal(before, Hash(path));
        Assert.False(Directory.Exists(_temp.Combine("backups")));
    }

    [Fact]
    public void Write_CellFilledAfterPrecheck_FailsWithoutChanges()
    {
        var path = SaveMonthFile(new TimesheetFixtureBuilder(), _nov03);
        var plan = PlanFor(_nov03, ("#282511", 4m));
        SaveMonthFile(new TimesheetFixtureBuilder().WithHours("E11", 1m), _nov03);
        var before = Hash(path);

        var result = _writer.Write(plan, _settings);

        Assert.False(result.Success);
        var issue = Assert.Single(result.Issues);
        Assert.Equal((PrecheckIssueCode.ExcelCellNotEmpty, "E11"), (issue.Code, issue.CellAddress));
        Assert.Equal(before, Hash(path));
    }

    [Fact]
    public void Write_RowsMovedAfterPrecheck_FailsWithoutChanges()
    {
        var path = SaveMonthFile(new TimesheetFixtureBuilder(), _nov03);
        var plan = PlanFor(_nov03, ("#282511", 4m));
        SaveMonthFile(new TimesheetFixtureBuilder().WithTicket(11, "#999999").WithTicket(15, "#282511"), _nov03);
        var before = Hash(path);

        var result = _writer.Write(plan, _settings);

        Assert.False(result.Success);
        Assert.Equal(PrecheckIssueCode.ExcelUnexpectedError, Assert.Single(result.Issues).Code);
        Assert.Equal(before, Hash(path));
    }

    [Fact]
    public void Write_FileCreatedByOthersAfterPrecheck_DoesNotOverwrite()
    {
        new TimesheetFixtureBuilder().SaveTo(_settings.TemplateFilePath);
        var plan = PlanFor(_nov03, ("#282511", 4m));
        var path = SaveMonthFile(new TimesheetFixtureBuilder().WithTicket(16, "#777777"), _nov03);
        var before = Hash(path);

        var result = _writer.Write(plan, _settings);

        Assert.False(result.Success);
        Assert.Equal(before, Hash(path));
    }

    [Fact]
    public void Write_FileDeletedAfterPrecheck_Fails()
    {
        var path = SaveMonthFile(new TimesheetFixtureBuilder(), _nov03);
        var plan = PlanFor(_nov03, ("#282511", 4m));
        File.Delete(path);

        var result = _writer.Write(plan, _settings);

        Assert.False(result.Success);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Write_KeepsFormulasValidationsAndSetsFullCalculation()
    {
        var path = SaveMonthFile(new TimesheetFixtureBuilder(), _nov03);
        int validationsBefore;
        using (var original = new XLWorkbook(path))
        {
            validationsBefore = Sheet(original).DataValidations.Count();
        }

        Assert.True(_writer.Write(PlanFor(_nov03, ("#282511", 4m), ("#300001", 1m)), _settings).Success);

        using var workbook = new XLWorkbook(path);
        var sheet = Sheet(workbook);
        Assert.True(workbook.FullCalculationOnLoad);
        Assert.Equal(validationsBefore, sheet.DataValidations.Count());
        Assert.Equal("DATE(A3,B3,1)", sheet.Cell("C7").FormulaA1);
        Assert.Equal("SUM(C19:AG19)", sheet.Cell("AA3").FormulaA1);
    }

    [Fact]
    public void Write_BackupServiceCalledOnceForExistingFile()
    {
        var path = SaveMonthFile(new TimesheetFixtureBuilder(), _nov03);
        var backup = Substitute.For<IExcelBackupService>();
        backup.Backup(path).Returns(_temp.Combine("b.xlsx"));
        var writer = new ExcelTimesheetWriter(new ExcelFileLocator(), backup, NullLogger<ExcelTimesheetWriter>.Instance);

        var result = writer.Write(PlanFor(_nov03, ("#282511", 4m)), _settings);

        Assert.True(result.Success);
        backup.Received(1).Backup(path);
        Assert.Equal(_temp.Combine("b.xlsx"), result.BackupPath);
    }

    [Fact]
    public void Write_BackupFails_UnexpectedErrorAndFileUnchanged()
    {
        var path = SaveMonthFile(new TimesheetFixtureBuilder(), _nov03);
        var before = Hash(path);
        var backup = Substitute.For<IExcelBackupService>();
        backup.Backup(Arg.Any<string>()).Returns(_ => throw new IOException("backup disk full"));
        var writer = new ExcelTimesheetWriter(new ExcelFileLocator(), backup, NullLogger<ExcelTimesheetWriter>.Instance);

        var result = writer.Write(PlanFor(_nov03, ("#282511", 4m)), _settings);

        Assert.False(result.Success);
        Assert.Equal(PrecheckIssueCode.ExcelUnexpectedError, Assert.Single(result.Issues).Code);
        Assert.Equal(before, Hash(path));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    [Fact]
    public void Write_NewRowAndLeave_NoteStaysOnNoteRow()
    {
        var path = SaveMonthFile(new TimesheetFixtureBuilder(), _nov03);
        var plan = PlanWith(new DailyReportData(_nov03, [new ReportEntry("#300001 mô tả", 4m)], "AM休"));

        Assert.True(_writer.Write(plan, _settings).Success);

        using var workbook = new XLWorkbook(path);
        var sheet = Sheet(workbook);
        Assert.Equal("#300001", sheet.Cell("B18").GetString());
        Assert.Equal("Note", sheet.Cell("B20").GetString());
        Assert.Equal("AM休", sheet.Cell("E20").GetString());
        Assert.True(sheet.Cell("E19").Value.IsBlank || sheet.Cell("E19").HasFormula);
    }

    [Fact]
    public void Write_LeaveOnly_WritesOnlyNote()
    {
        var path = SaveMonthFile(new TimesheetFixtureBuilder(), _nov03);

        Assert.True(_writer.Write(PlanWith(new DailyReportData(_nov03, [], "休み")), _settings).Success);

        using var workbook = new XLWorkbook(path);
        var sheet = Sheet(workbook);
        Assert.Equal("休み", sheet.Cell("E19").GetString());
        Assert.True(sheet.Cell("E11").Value.IsBlank);
    }

    [Fact]
    public void Write_NoteFilledAfterPrecheck_ExcelNoteNotEmptyAndFileUnchanged()
    {
        var path = SaveMonthFile(new TimesheetFixtureBuilder(), _nov03);
        var plan = PlanWith(new DailyReportData(_nov03, [new ReportEntry("#282511", 4m)], "AM休"));
        SaveMonthFile(new TimesheetFixtureBuilder().WithText("E19", "PM休"), _nov03);
        var before = Hash(path);

        var result = _writer.Write(plan, _settings);

        Assert.False(result.Success);
        Assert.Equal(PrecheckIssueCode.ExcelNoteNotEmpty, Assert.Single(result.Issues).Code);
        Assert.Equal(before, Hash(path));
    }

    private ExcelWritePlan PlanFor(DateOnly date, params (string Ticket, decimal Hours)[] entries) =>
        PlanWith(new DailyReportData(date, [.. entries.Select(e => new ReportEntry(e.Ticket, e.Hours))]));

    private ExcelWritePlan PlanWith(DailyReportData report)
    {
        var precheck = _writer.Precheck(report, _settings);
        Assert.True(precheck.IsOk, string.Join("; ", precheck.Issues.Select(i => i.Message)));
        return precheck.Plan!;
    }

    private string SaveMonthFile(TimesheetFixtureBuilder builder, DateOnly date)
    {
        var path = new ExcelFileLocator().ResolveFilePath(date, _settings);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return builder.SaveTo(path);
    }

    private static IXLWorksheet Sheet(XLWorkbook workbook) => workbook.Worksheet(TimesheetFixtureBuilder.DefaultWorksheetName);

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
}
