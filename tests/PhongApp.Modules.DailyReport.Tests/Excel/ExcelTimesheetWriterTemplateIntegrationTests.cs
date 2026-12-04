using ClosedXML.Excel;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PhongApp.Core.Settings;
using PhongApp.Core.Time;
using PhongApp.Modules.DailyReport.Excel;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Tests.Excel.Fixtures;

namespace PhongApp.Modules.DailyReport.Tests.Excel;

/// <summary>
/// Runs against the anonymized real template (decision Q3) when the user has placed it in TestData; skipped otherwise.
/// The template is never modified: it is used as the "create from template" source for a temp month file.
/// </summary>
public sealed class ExcelTimesheetWriterTemplateIntegrationTests : IDisposable
{
    private static readonly string _templatePath = Path.Combine(AppContext.BaseDirectory, "TestData", "timesheet-template.xlsx");

    private readonly TempDir _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void PrecheckAndWrite_RealTemplate_WritesHoursAndExtendsTotals()
    {
        Assert.SkipUnless(File.Exists(_templatePath), "TestData/timesheet-template.xlsx is not present (optional, supplied by the user).");

        var settings = new ExcelSettings
        {
            Folder = _temp.Combine("{yyyy}"),
            FileNamePattern = "timesheet_{yyyyMM}.xlsx",
            TemplateFilePath = _templatePath,
            DefaultProjectName = "ProjectX",
        };
        var paths = Substitute.For<IAppPaths>();
        paths.BackupsDir.Returns(_temp.Combine("backups"));
        var writer = new ExcelTimesheetWriter(
            new ExcelFileLocator(), new ExcelBackupService(paths, Substitute.For<IClock>()), NullLogger<ExcelTimesheetWriter>.Instance);

        string? existingTicket;
        using (var template = new XLWorkbook(_templatePath))
        {
            var layout = TimesheetLayoutReader.Read(template, settings);
            Assert.Null(layout.Issue);
            var firstRow = layout.Layout!.TaskRowsByKey.Values.DefaultIfEmpty().Min();
            existingTicket = firstRow == 0 ? null : template.Worksheet(layout.Layout.WorksheetName).Cell(firstRow, 2).GetString().Trim();
        }

        var date = new DateOnly(2026, 11, 3);
        List<ReportEntry> entries = [new ReportEntry("#900001", 2m)];
        if (existingTicket is not null)
        {
            entries.Insert(0, new ReportEntry(existingTicket, 4m));
        }

        var precheck = writer.Precheck(new DailyReportData(date, entries), settings);
        Assert.True(precheck.IsOk, string.Join("; ", precheck.Issues.Select(i => i.Message)));
        var result = writer.Write(precheck.Plan!, settings);
        Assert.True(result.Success, string.Join("; ", result.Issues.Select(i => i.Message)));

        using var written = new XLWorkbook(precheck.Plan!.FilePath);
        var check = TimesheetLayoutReader.Read(written, settings).Layout!;
        var sheet = written.Worksheet(check.WorksheetName);
        var column = check.DayColumn(date.Day);
        var newRow = check.TaskRowsByKey[TicketNormalizer.ToMatchKey("#900001")];
        Assert.Equal(check.TotalRow - 1, newRow);
        Assert.Equal(2.0 / 24.0, sheet.Cell(newRow, column).Value.GetUnifiedNumber(), 9);
        Assert.Equal("h:mm", sheet.Cell(newRow, column).Style.NumberFormat.Format);
        Assert.EndsWith($"{newRow})", sheet.Cell(check.TotalRow, column).FormulaA1, StringComparison.Ordinal);
    }
}
