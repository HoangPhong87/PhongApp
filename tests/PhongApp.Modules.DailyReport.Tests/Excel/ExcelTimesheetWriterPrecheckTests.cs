using System.Security.Cryptography;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PhongApp.Modules.DailyReport.Excel;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Tests.Excel.Fixtures;

namespace PhongApp.Modules.DailyReport.Tests.Excel;

public sealed class ExcelTimesheetWriterPrecheckTests : IDisposable
{
    private static readonly DateOnly _nov03 = new(2026, 11, 3);

    private readonly TempDir _temp = new();
    private readonly IExcelBackupService _backup = Substitute.For<IExcelBackupService>();
    private readonly ExcelTimesheetWriter _writer;
    private readonly ExcelSettings _settings;

    public ExcelTimesheetWriterPrecheckTests()
    {
        _writer = new ExcelTimesheetWriter(new ExcelFileLocator(), _backup, NullLogger<ExcelTimesheetWriter>.Instance);
        _settings = new ExcelSettings
        {
            Folder = _temp.Combine("R", "{yyyy}"),
            FileNamePattern = "timesheet_{yyyyMM}.xlsx",
            TemplateFilePath = _temp.Combine("template.xlsx"),
            WorksheetName = TimesheetFixtureBuilder.DefaultWorksheetName,
        };
    }

    private string TargetPath => _temp.Combine("R", "2026", "timesheet_202611.xlsx");

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Precheck_ExistingTicketEmptyCell_PlansWrite()
    {
        SaveTarget(new TimesheetFixtureBuilder());

        var result = _writer.Precheck(Report(("#282511", 4m)), _settings);

        Assert.True(result.IsOk);
        var plan = result.Plan!;
        Assert.Equal(TargetPath, plan.FilePath);
        Assert.False(plan.CreateFromTemplate);
        Assert.Equal(_nov03, plan.Date);
        Assert.Equal(5, plan.DayColumn);
        Assert.Equal([new ExcelCellWrite(11, "E11", "#282511", 4m)], plan.ExistingRowWrites);
        Assert.Empty(plan.NewRows);
    }

    [Fact]
    public void Precheck_CellHasHours_ExcelCellNotEmpty()
    {
        SaveTarget(new TimesheetFixtureBuilder().WithHours("E11", 2m));

        var result = _writer.Precheck(Report(("#282511", 4m)), _settings);

        Assert.False(result.IsOk);
        Assert.Null(result.Plan);
        var issue = Assert.Single(result.Issues);
        Assert.Equal((IssueTarget.Excel, PrecheckIssueCode.ExcelCellNotEmpty, "E11"), (issue.Target, issue.Code, issue.CellAddress));
        Assert.Equal("Ô E11 — ticket #282511, ngày 03 — đã có 2:00", issue.Message);
    }

    [Fact]
    public void Precheck_CellIsZero_TreatedAsEmpty()
    {
        SaveTarget(new TimesheetFixtureBuilder().WithHours("E11", 0m));

        Assert.True(_writer.Precheck(Report(("#282511", 4m)), _settings).IsOk);
    }

    [Theory]
    [InlineData("text", "\"text\"")]
    [InlineData("=1+1", "công thức")]
    public void Precheck_CellHasTextOrFormula_ExcelCellNotEmpty(string content, string shown)
    {
        var builder = new TimesheetFixtureBuilder();
        using (var workbook = builder.Build())
        {
            var cell = workbook.Worksheet(1).Cell("E11");
            if (content.StartsWith('='))
            {
                cell.FormulaA1 = content[1..];
            }
            else
            {
                cell.Value = content;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(TargetPath)!);
            workbook.SaveAs(TargetPath);
        }

        var issue = Assert.Single(_writer.Precheck(Report(("#282511", 4m)), _settings).Issues);

        Assert.Equal(PrecheckIssueCode.ExcelCellNotEmpty, issue.Code);
        Assert.EndsWith($"đã có {shown}", issue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Precheck_SeveralConflicts_AllReported()
    {
        SaveTarget(new TimesheetFixtureBuilder().WithHours("E10", 1m).WithHours("E11", 1.5m));

        var result = _writer.Precheck(Report(("#289126", 1m), ("#282511", 1m), ("#300001", 1m)), _settings);

        Assert.Equal(["E10", "E11"], result.Issues.Select(i => i.CellAddress));
    }

    [Fact]
    public void Precheck_FullWidthAndUnknownTickets_MatchedOrNewRow()
    {
        SaveTarget(new TimesheetFixtureBuilder());

        var plan = _writer.Precheck(Report(("＃282511", 4m), ("#300001", 2m)), _settings).Plan!;

        Assert.Equal([new ExcelCellWrite(11, "E11", "#282511", 4m)], plan.ExistingRowWrites);
        Assert.Equal([new ReportEntry("#300001", 2m)], plan.NewRows);
    }

    [Fact]
    public void Precheck_TypedForms_MatchedByCanonicalExcelLabel()
    {
        SaveTarget(new TimesheetFixtureBuilder().WithTicket(15, "Refactor +free test"));
        var report = new DailyReportData(_nov03, [
            new ReportEntry("Refactor + free test", 1m, IsFixed: true),
            new ReportEntry("282511", 2m),
            new ReportEntry("#289126 mô tả", 1m),
            new ReportEntry("#300001のフィードバック を対応します。", 1m),
            new ReportEntry("bug 300002", 1m),
        ]);

        var plan = _writer.Precheck(report, _settings).Plan!;

        Assert.Equal(
            [new ExcelCellWrite(15, "E15", "Refactor + free test", 1m), new ExcelCellWrite(11, "E11", "#282511", 2m), new ExcelCellWrite(10, "E10", "#289126", 1m)],
            plan.ExistingRowWrites);
        Assert.Equal(["#300001", "bug 300002"], plan.NewRows.Select(e => e.Ticket));
    }

    [Fact]
    public void Precheck_LeaveEmptyNoteCell_PlansNoteWrite()
    {
        SaveTarget(new TimesheetFixtureBuilder());

        var plan = _writer.Precheck(Report(("#282511", 4m)) with { LeaveNote = "AM休" }, _settings).Plan!;

        Assert.Equal(new ExcelNoteWrite(19, "E19", "AM休"), plan.NoteWrite);
    }

    [Fact]
    public void Precheck_LeaveOnly_PlansOnlyNote()
    {
        SaveTarget(new TimesheetFixtureBuilder());

        var plan = _writer.Precheck(new DailyReportData(_nov03, [], "休み"), _settings).Plan!;

        Assert.Empty(plan.ExistingRowWrites);
        Assert.Empty(plan.NewRows);
        Assert.Equal(new ExcelNoteWrite(19, "E19", "休み"), plan.NoteWrite);
    }

    [Fact]
    public void Precheck_NoLeave_NoNoteWriteEvenWithoutNoteRow()
    {
        SaveTarget(new TimesheetFixtureBuilder().WithoutNoteRow());

        var result = _writer.Precheck(Report(("#282511", 4m)), _settings);

        Assert.True(result.IsOk);
        Assert.Null(result.Plan!.NoteWrite);
    }

    [Fact]
    public void Precheck_NoteCellSameText_NothingToWrite()
    {
        SaveTarget(new TimesheetFixtureBuilder().WithText("E19", " AM休 "));

        var result = _writer.Precheck(Report(("#282511", 4m)) with { LeaveNote = "AM休" }, _settings);

        Assert.True(result.IsOk);
        Assert.Null(result.Plan!.NoteWrite);
    }

    [Fact]
    public void Precheck_NoteCellOtherText_ExcelNoteNotEmpty()
    {
        SaveTarget(new TimesheetFixtureBuilder().WithText("E19", "PM休"));

        var issue = Assert.Single(_writer.Precheck(Report(("#282511", 4m)) with { LeaveNote = "AM休" }, _settings).Issues);

        Assert.Equal((PrecheckIssueCode.ExcelNoteNotEmpty, "E19"), (issue.Code, issue.CellAddress));
        Assert.Equal("Ô E19 — Note ngày 03 — đã có \"PM休\"", issue.Message);
    }

    [Fact]
    public void Precheck_LeaveWithoutNoteRow_NoteRowNotFound()
    {
        SaveTarget(new TimesheetFixtureBuilder().WithoutNoteRow());

        var issue = Assert.Single(_writer.Precheck(Report(("#282511", 4m)) with { LeaveNote = "AM休" }, _settings).Issues);

        Assert.Equal(PrecheckIssueCode.NoteRowNotFound, issue.Code);
        Assert.Equal("File Excel không có dòng 'Note' dưới dòng 'Tổng thời gian' để ghi ngày nghỉ", issue.Message);
    }

    [Fact]
    public void Precheck_TargetMissingTemplatePresent_CreateFromTemplate()
    {
        new TimesheetFixtureBuilder().WithTicket(15, "#300001").SaveTo(_settings.TemplateFilePath);

        var result = _writer.Precheck(Report(("#300001", 4m)), _settings);

        Assert.True(result.IsOk);
        var plan = result.Plan!;
        Assert.True(plan.CreateFromTemplate);
        Assert.Equal(_settings.TemplateFilePath, plan.TemplatePath);
        Assert.Equal(TargetPath, plan.FilePath);
        Assert.Equal([new ExcelCellWrite(15, "E15", "#300001", 4m)], plan.ExistingRowWrites);
        Assert.False(File.Exists(TargetPath));
        Assert.False(Directory.Exists(_temp.Combine("R")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Precheck_TargetAndTemplateMissing_TemplateNotFound(bool templateConfigured)
    {
        var settings = templateConfigured ? _settings : _settings with { TemplateFilePath = "" };

        var issue = Assert.Single(_writer.Precheck(Report(("#1", 1m)), settings).Issues);

        Assert.Equal(PrecheckIssueCode.TemplateNotFound, issue.Code);
    }

    [Fact]
    public void Precheck_FileLocked_ExcelFileLocked()
    {
        SaveTarget(new TimesheetFixtureBuilder());
        using var hold = new FileStream(TargetPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var issue = Assert.Single(_writer.Precheck(Report(("#282511", 1m)), _settings).Issues);

        Assert.Equal(PrecheckIssueCode.ExcelFileLocked, issue.Code);
        Assert.Equal("File Excel đang mở. Hãy đóng file Excel rồi bấm Thử lại.", issue.Message);
    }

    [Fact]
    public void Precheck_FileReadOnly_TargetFolderNotWritable()
    {
        SaveTarget(new TimesheetFixtureBuilder());
        File.SetAttributes(TargetPath, FileAttributes.ReadOnly);
        try
        {
            var issue = Assert.Single(_writer.Precheck(Report(("#282511", 1m)), _settings).Issues);

            Assert.Equal(PrecheckIssueCode.TargetFolderNotWritable, issue.Code);
        }
        finally
        {
            File.SetAttributes(TargetPath, FileAttributes.Normal);
        }
    }

    [Theory]
    [InlineData("", "timesheet.xlsx")]
    [InlineData("X", "  ")]
    public void Precheck_NotConfigured_ExcelNotConfigured(string folder, string pattern)
    {
        var settings = _settings with { Folder = folder, FileNamePattern = pattern };

        var issue = Assert.Single(_writer.Precheck(Report(("#1", 1m)), settings).Issues);

        Assert.Equal(PrecheckIssueCode.ExcelNotConfigured, issue.Code);
    }

    [Fact]
    public void Precheck_InvalidPattern_ExcelNotConfigured()
    {
        var issue = Assert.Single(_writer.Precheck(Report(("#1", 1m)), _settings with { FileNamePattern = "a|b.xlsx" }).Issues);

        Assert.Equal(PrecheckIssueCode.ExcelNotConfigured, issue.Code);
    }

    [Fact]
    public void Precheck_FolderUnderAFile_TargetFolderNotWritable()
    {
        File.WriteAllText(_temp.Combine("afile.txt"), "x");
        var settings = _settings with { Folder = _temp.Combine("afile.txt", "sub") };

        var issue = Assert.Single(_writer.Precheck(Report(("#1", 1m)), settings).Issues);

        Assert.Equal(PrecheckIssueCode.TargetFolderNotWritable, issue.Code);
    }

    [Fact]
    public void Precheck_InvalidXlsxBytes_ExcelFileUnreadable()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(TargetPath)!);
        File.WriteAllBytes(TargetPath, [0x50, 0x4B, 1, 2, 3, 4, 5]);

        var issue = Assert.Single(_writer.Precheck(Report(("#1", 1m)), _settings).Issues);

        Assert.Equal(PrecheckIssueCode.ExcelFileUnreadable, issue.Code);
    }

    [Fact]
    public void Precheck_WrongWorksheet_IssueFromLayoutReader()
    {
        SaveTarget(new TimesheetFixtureBuilder().WithWorksheetName("Other"));

        var issue = Assert.Single(_writer.Precheck(Report(("#1", 1m)), _settings).Issues);

        Assert.Equal(PrecheckIssueCode.WorksheetNotFound, issue.Code);
    }

    [Fact]
    public void Precheck_DoesNotModifyFile()
    {
        SaveTarget(new TimesheetFixtureBuilder().WithHours("E11", 2m));
        var before = Hash(TargetPath);
        var writeTime = File.GetLastWriteTimeUtc(TargetPath);

        _writer.Precheck(Report(("#282511", 4m), ("#289126", 1m), ("#300001", 1m)), _settings);

        Assert.Equal(before, Hash(TargetPath));
        Assert.Equal(writeTime, File.GetLastWriteTimeUtc(TargetPath));
        _backup.DidNotReceive().Backup(Arg.Any<string>());
    }

    private static DailyReportData Report(params (string Ticket, decimal Hours)[] entries) =>
        new(_nov03, [.. entries.Select(e => new ReportEntry(e.Ticket, e.Hours))]);

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    private void SaveTarget(TimesheetFixtureBuilder builder)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(TargetPath)!);
        builder.SaveTo(TargetPath);
    }
}
