using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PhongApp.Core.Settings;
using PhongApp.Core.Time;
using PhongApp.Modules.DailyReport.Excel;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Submit;

namespace PhongApp.Modules.DailyReport.Tests.Submit;

public sealed class DailyReportSubmitterTests
{
    private static readonly DateOnly _today = new(2026, 12, 3);
    private static readonly DailyReportData _report = new(_today, [new ReportEntry("#282511", 4m)]);
    private static readonly SheetTarget _target = new("FAKE-id", "2026-12", "E3");
    private static readonly PrecheckIssue _sheetIssue = new(IssueTarget.Sheet, PrecheckIssueCode.TabNotFound, "Không có tab '2026-12' trong Sheet.");
    private static readonly PrecheckIssue _excelIssue = new(IssueTarget.Excel, PrecheckIssueCode.ExcelCellNotEmpty, "Ô E11 …", "E11");

    private readonly DailyReportSettings _settings = new()
    {
        Sheet = new SheetSettings { SpreadsheetUrl = "https://docs.google.com/spreadsheets/d/FAKE-id/edit", PersonName = "Test User A" },
        Excel = new ExcelSettings { Folder = @"X:\Reports", TemplateFilePath = @"X:\template.xlsx" },
    };

    private readonly IDailyReportSettingsAccessor _accessor = Substitute.For<IDailyReportSettingsAccessor>();
    private readonly IExcelTimesheetWriter _excel = Substitute.For<IExcelTimesheetWriter>();
    private readonly IGoogleSheetWriter _sheet = Substitute.For<IGoogleSheetWriter>();
    private readonly IStateStore _state = Substitute.For<IStateStore>();
    private readonly IClock _clock = Substitute.For<IClock>();
    private readonly ExcelWritePlan _plan = new(@"X:\Reports\f.xlsx", false, null, _today, 5, [new ExcelCellWrite(11, "E11", "#282511", 4m)], []);
    private readonly DailyReportSubmitter _submitter;
    private readonly string _sheetText;

    public DailyReportSubmitterTests()
    {
        _accessor.Load().Returns(_settings);
        _clock.Now.Returns(new DateTime(2026, 12, 3, 17, 35, 0));
        _state.Current.Returns(new AppState { LastReminderShownDate = new DateOnly(2026, 12, 2) });
        _sheetText = new ReportFormatter().FormatSheetText(_report, _settings);
        ExcelPrecheckOk();
        SheetPrecheckOk();
        _excel.Write(_plan, _settings.Excel).Returns(new ExcelWriteResult(true, @"X:\backup.xlsx", []));
        _sheet.WriteAsync(_target, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new SheetWriteResult(true, []));
        _submitter = new DailyReportSubmitter(
            _accessor, new ReportFormatter(), _excel, _sheet, _state, _clock, NullLogger<DailyReportSubmitter>.Instance);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SubmitAsync_SheetIssue_NothingWritten()
    {
        _sheet.PrecheckAsync(_today, _settings.Sheet, Arg.Any<CancellationToken>()).Returns(new SheetPrecheckResult(null, [_sheetIssue]));

        var result = await _submitter.SubmitAsync(_report, Ct);

        AssertNoWrites();
        Assert.Equal(SubmitOutcome.PrecheckFailed, result.Outcome);
        Assert.Equal((TargetStatus.NotAttempted, TargetStatus.NotAttempted), (result.Excel, result.Sheet));
        Assert.Equal(SubmitTargets.Both, result.RemainingTargets);
        Assert.Equal([_sheetIssue], result.Issues);
        _state.DidNotReceiveWithAnyArgs().Save(default!);
    }

    [Fact]
    public async Task SubmitAsync_ExcelIssue_NothingWritten()
    {
        _excel.Precheck(_report, _settings.Excel).Returns(new ExcelPrecheckResult(null, [_excelIssue]));

        var result = await _submitter.SubmitAsync(_report, Ct);

        AssertNoWrites();
        Assert.Equal(SubmitOutcome.PrecheckFailed, result.Outcome);
        Assert.Equal([_excelIssue], result.Issues);
    }

    [Fact]
    public async Task SubmitAsync_BothIssues_SheetFirstThenExcel()
    {
        _excel.Precheck(_report, _settings.Excel).Returns(new ExcelPrecheckResult(null, [_excelIssue]));
        _sheet.PrecheckAsync(_today, _settings.Sheet, Arg.Any<CancellationToken>()).Returns(new SheetPrecheckResult(null, [_sheetIssue]));

        var result = await _submitter.SubmitAsync(_report, Ct);

        AssertNoWrites();
        Assert.Equal([_sheetIssue, _excelIssue], result.Issues);
    }

    [Fact]
    public async Task SubmitAsync_BothOk_WritesExcelThenSheet()
    {
        var result = await _submitter.SubmitAsync(_report, Ct);

        Received.InOrder(() =>
        {
            _excel.Write(_plan, _settings.Excel);
            _sheet.WriteAsync(_target, _sheetText, Arg.Any<CancellationToken>());
        });
        Assert.Equal(SubmitOutcome.Success, result.Outcome);
        Assert.Equal((TargetStatus.Written, TargetStatus.Written), (result.Excel, result.Sheet));
        Assert.Equal(SubmitTargets.None, result.RemainingTargets);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task SubmitAsync_LeaveOnly_SheetSkippedAndSuccess()
    {
        var leave = new DailyReportData(_today, [], "休み");
        _excel.Precheck(leave, _settings.Excel).Returns(new ExcelPrecheckResult(_plan, []));

        var result = await _submitter.SubmitAsync(leave, Ct);

        _excel.Received(1).Write(_plan, _settings.Excel);
        await _sheet.DidNotReceiveWithAnyArgs().PrecheckAsync(default, default!, Ct);
        await _sheet.DidNotReceiveWithAnyArgs().WriteAsync(default!, default!, Ct);
        Assert.Equal(SubmitOutcome.Success, result.Outcome);
        Assert.Equal((TargetStatus.Written, TargetStatus.Skipped), (result.Excel, result.Sheet));
        Assert.Equal(SubmitTargets.None, result.RemainingTargets);
        Assert.Equal("Note: 休み", result.ClipboardText);
        _state.Received(1).Save(Arg.Is<AppState>(s => s.LastReminderShownDate == _today));
    }

    [Fact]
    public async Task SubmitAsync_LeaveOnlyExcelIssue_SheetNotChecked()
    {
        var leave = new DailyReportData(_today, [], "休み");
        _excel.Precheck(leave, _settings.Excel).Returns(new ExcelPrecheckResult(null, [_excelIssue]));

        var result = await _submitter.SubmitAsync(leave, Ct);

        await _sheet.DidNotReceiveWithAnyArgs().PrecheckAsync(default, default!, Ct);
        Assert.Equal(SubmitOutcome.PrecheckFailed, result.Outcome);
        Assert.Equal(SubmitTargets.Excel, result.RemainingTargets);
        Assert.Equal([_excelIssue], result.Issues);
    }

    [Fact]
    public async Task SubmitAsync_SheetWriteFails_PartiallyWritten()
    {
        var writeIssue = new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.GoogleNetworkError, "Không kết nối được Google.");
        _sheet.WriteAsync(_target, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new SheetWriteResult(false, [writeIssue]));

        var result = await _submitter.SubmitAsync(_report, Ct);

        Assert.Equal(SubmitOutcome.PartiallyWritten, result.Outcome);
        Assert.Equal((TargetStatus.Written, TargetStatus.Failed), (result.Excel, result.Sheet));
        Assert.Equal(SubmitTargets.Sheet, result.RemainingTargets);
        Assert.Equal([writeIssue], result.Issues);
        _state.DidNotReceiveWithAnyArgs().Save(default!);
    }

    [Fact]
    public async Task SubmitAsync_SheetWriteThrows_PartiallyWrittenUnexpected()
    {
        _sheet.WriteAsync(_target, Arg.Any<string>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("boom"));

        var result = await _submitter.SubmitAsync(_report, Ct);

        Assert.Equal(SubmitOutcome.PartiallyWritten, result.Outcome);
        Assert.Equal(PrecheckIssueCode.SheetUnexpectedError, Assert.Single(result.Issues).Code);
    }

    [Fact]
    public async Task SubmitAsync_CancelledDuringSheetWrite_PartiallyWritten()
    {
        using var cts = new CancellationTokenSource();
        _sheet.WriteAsync(_target, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            cts.Cancel();
            return Task.FromException<SheetWriteResult>(new OperationCanceledException(cts.Token));
        });

        var result = await _submitter.SubmitAsync(_report, cts.Token);

        Assert.Equal(SubmitOutcome.PartiallyWritten, result.Outcome);
        Assert.Equal(SubmitTargets.Sheet, result.RemainingTargets);
    }

    [Fact]
    public async Task SubmitAsync_CancelledBeforeWrites_Throws()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _submitter.SubmitAsync(_report, cts.Token));

        AssertNoWrites();
    }

    [Fact]
    public async Task RetryFailedAsync_AfterPartial_OnlySheetAndSuccess()
    {
        _sheet.WriteAsync(_target, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(
            new SheetWriteResult(false, [new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.GoogleNetworkError, "net")]),
            new SheetWriteResult(true, []));
        var partial = await _submitter.SubmitAsync(_report, Ct);
        _excel.ClearReceivedCalls();
        _sheet.ClearReceivedCalls();

        var result = await _submitter.RetryFailedAsync(partial, _report, Ct);

        _excel.DidNotReceiveWithAnyArgs().Precheck(default!, default!);
        _excel.DidNotReceiveWithAnyArgs().Write(default!, default!);
        await _sheet.Received(1).PrecheckAsync(_today, _settings.Sheet, Arg.Any<CancellationToken>());
        await _sheet.Received(1).WriteAsync(_target, _sheetText, Arg.Any<CancellationToken>());
        Assert.Equal(SubmitOutcome.Success, result.Outcome);
        Assert.Equal((TargetStatus.Written, TargetStatus.Written), (result.Excel, result.Sheet));
        Assert.Equal(SubmitTargets.None, result.RemainingTargets);
        _state.Received(1).Save(Arg.Is<AppState>(s => s.LastReminderShownDate == _today));
    }

    [Fact]
    public async Task RetryFailedAsync_SheetPrecheckStillFails_StaysPartial()
    {
        var partial = PartialResult();
        _sheet.PrecheckAsync(_today, _settings.Sheet, Arg.Any<CancellationToken>()).Returns(new SheetPrecheckResult(null, [_sheetIssue]));

        var result = await _submitter.RetryFailedAsync(partial, _report, Ct);

        Assert.Equal(SubmitOutcome.PartiallyWritten, result.Outcome);
        Assert.Equal((TargetStatus.Written, TargetStatus.Failed), (result.Excel, result.Sheet));
        Assert.Equal(SubmitTargets.Sheet, result.RemainingTargets);
        Assert.Equal([_sheetIssue], result.Issues);
        await _sheet.DidNotReceiveWithAnyArgs().WriteAsync(default!, default!, Ct);
    }

    [Fact]
    public async Task RetryFailedAsync_NothingWrittenBefore_FullSubmit()
    {
        var failed = new SubmitResult(SubmitOutcome.PrecheckFailed, TargetStatus.NotAttempted, TargetStatus.NotAttempted, [_sheetIssue], "c")
        {
            RemainingTargets = SubmitTargets.Both,
        };

        var result = await _submitter.RetryFailedAsync(failed, _report, Ct);

        _excel.Received(1).Write(_plan, _settings.Excel);
        Assert.Equal(SubmitOutcome.Success, result.Outcome);
    }

    [Fact]
    public async Task RetryFailedAsync_NothingRemaining_ReturnsPrevious()
    {
        var done = new SubmitResult(SubmitOutcome.Success, TargetStatus.Written, TargetStatus.Written, [], "c");

        Assert.Same(done, await _submitter.RetryFailedAsync(done, _report, Ct));
        AssertNoWrites();
    }

    [Fact]
    public async Task SubmitAsync_ExcelWriteFails_WriteFailedSheetNotAttempted()
    {
        var writeIssue = new PrecheckIssue(IssueTarget.Excel, PrecheckIssueCode.ExcelFileLocked, "File Excel đang mở.");
        _excel.Write(_plan, _settings.Excel).Returns(new ExcelWriteResult(false, null, [writeIssue]));

        var result = await _submitter.SubmitAsync(_report, Ct);

        Assert.Equal(SubmitOutcome.WriteFailed, result.Outcome);
        Assert.Equal((TargetStatus.Failed, TargetStatus.NotAttempted), (result.Excel, result.Sheet));
        Assert.Equal(SubmitTargets.Both, result.RemainingTargets);
        Assert.Equal([writeIssue], result.Issues);
        await _sheet.DidNotReceiveWithAnyArgs().WriteAsync(default!, default!, Ct);
    }

    [Fact]
    public async Task SubmitAsync_ExcelWriteThrows_WriteFailedUnexpected()
    {
        _excel.Write(_plan, _settings.Excel).Throws(new InvalidOperationException("boom"));

        var result = await _submitter.SubmitAsync(_report, Ct);

        Assert.Equal(SubmitOutcome.WriteFailed, result.Outcome);
        Assert.Equal(PrecheckIssueCode.ExcelUnexpectedError, Assert.Single(result.Issues).Code);
    }

    [Fact]
    public async Task SubmitAsync_ExcelPrecheckThrows_UnexpectedIssueNoWrites()
    {
        _excel.Precheck(_report, _settings.Excel).Throws(new InvalidOperationException("boom"));

        var result = await _submitter.SubmitAsync(_report, Ct);

        AssertNoWrites();
        Assert.Equal(SubmitOutcome.PrecheckFailed, result.Outcome);
        Assert.Equal(PrecheckIssueCode.ExcelUnexpectedError, Assert.Single(result.Issues).Code);
    }

    [Fact]
    public async Task SubmitAsync_SheetPrecheckThrows_UnexpectedIssueNoWrites()
    {
        _sheet.PrecheckAsync(_today, _settings.Sheet, Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("boom"));

        var result = await _submitter.SubmitAsync(_report, Ct);

        AssertNoWrites();
        Assert.Equal(PrecheckIssueCode.SheetUnexpectedError, Assert.Single(result.Issues).Code);
    }

    [Fact]
    public async Task ClipboardText_InEveryOutcome()
    {
        var success = await _submitter.SubmitAsync(_report, Ct);
        _sheet.PrecheckAsync(_today, _settings.Sheet, Arg.Any<CancellationToken>()).Returns(new SheetPrecheckResult(null, [_sheetIssue]));
        var failed = await _submitter.SubmitAsync(_report, Ct);
        var excelOnly = await _submitter.SubmitExcelOnlyAsync(_report, Ct);

        foreach (var result in new[] { success, failed, excelOnly })
        {
            Assert.Contains(_sheetText, result.ClipboardText, StringComparison.Ordinal);
            Assert.Contains("#282511 — 4:00", result.ClipboardText, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task SubmitAsync_InvalidTemplate_PrecheckFailedWithoutSheetAccess()
    {
        _accessor.Load().Returns(_settings with { Template = "no placeholder" });

        var result = await _submitter.SubmitAsync(_report, Ct);

        Assert.Equal(SubmitOutcome.PrecheckFailed, result.Outcome);
        Assert.Equal(PrecheckIssueCode.SheetNotConfigured, Assert.Single(result.Issues).Code);
        Assert.Contains("#282511 — 4:00", result.ClipboardText, StringComparison.Ordinal);
        await _sheet.DidNotReceiveWithAnyArgs().PrecheckAsync(default, default!, Ct);
        _excel.DidNotReceiveWithAnyArgs().Precheck(default!, default!);
    }

    [Fact]
    public async Task Success_Today_SuppressesReminder()
    {
        await _submitter.SubmitAsync(_report, Ct);

        _state.Received(1).Save(Arg.Is<AppState>(s => s.LastReminderShownDate == _today));
    }

    [Fact]
    public async Task Success_PastDate_DoesNotTouchReminder()
    {
        var yesterday = _report with { Date = new DateOnly(2026, 12, 2) };
        _excel.Precheck(yesterday, _settings.Excel).Returns(new ExcelPrecheckResult(_plan, []));
        _sheet.PrecheckAsync(yesterday.Date, _settings.Sheet, Arg.Any<CancellationToken>()).Returns(new SheetPrecheckResult(_target, []));

        var result = await _submitter.SubmitAsync(yesterday, Ct);

        Assert.Equal(SubmitOutcome.Success, result.Outcome);
        _state.DidNotReceiveWithAnyArgs().Save(default!);
    }

    [Fact]
    public async Task Success_StateSaveFails_StillSuccess()
    {
        _state.When(s => s.Save(Arg.Any<AppState>())).Throw(new IOException("disk"));

        Assert.Equal(SubmitOutcome.Success, (await _submitter.SubmitAsync(_report, Ct)).Outcome);
    }

    [Fact]
    public async Task SubmitExcelOnlyAsync_ExcelOk_WritesExcelOnly()
    {
        var result = await _submitter.SubmitExcelOnlyAsync(_report, Ct);

        await _sheet.DidNotReceiveWithAnyArgs().PrecheckAsync(default, default!, Ct);
        await _sheet.DidNotReceiveWithAnyArgs().WriteAsync(default!, default!, Ct);
        _excel.Received(1).Write(_plan, _settings.Excel);
        Assert.Equal(SubmitOutcome.PartiallyWritten, result.Outcome);
        Assert.Equal((TargetStatus.Written, TargetStatus.NotAttempted), (result.Excel, result.Sheet));
        Assert.Equal(SubmitTargets.Sheet, result.RemainingTargets);
        _state.DidNotReceiveWithAnyArgs().Save(default!);
    }

    [Fact]
    public async Task SubmitExcelOnlyAsync_ExcelIssue_PrecheckFailedNoWrite()
    {
        _excel.Precheck(_report, _settings.Excel).Returns(new ExcelPrecheckResult(null, [_excelIssue]));

        var result = await _submitter.SubmitExcelOnlyAsync(_report, Ct);

        Assert.Equal(SubmitOutcome.PrecheckFailed, result.Outcome);
        Assert.Equal([_excelIssue], result.Issues);
        _excel.DidNotReceiveWithAnyArgs().Write(default!, default!);
        _state.DidNotReceiveWithAnyArgs().Save(default!);
    }

    [Fact]
    public async Task SubmitExcelOnlyAsync_ThenRetry_WritesSheetOnly()
    {
        var excelOnly = await _submitter.SubmitExcelOnlyAsync(_report, Ct);
        _excel.ClearReceivedCalls();

        var result = await _submitter.RetryFailedAsync(excelOnly, _report, Ct);

        _excel.DidNotReceiveWithAnyArgs().Write(default!, default!);
        Assert.Equal(SubmitOutcome.Success, result.Outcome);
    }

    private static SubmitResult PartialResult() =>
        new(SubmitOutcome.PartiallyWritten, TargetStatus.Written, TargetStatus.Failed, [], "c") { RemainingTargets = SubmitTargets.Sheet };

    private void ExcelPrecheckOk() => _excel.Precheck(_report, _settings.Excel).Returns(new ExcelPrecheckResult(_plan, []));

    private void SheetPrecheckOk() =>
        _sheet.PrecheckAsync(_today, _settings.Sheet, Arg.Any<CancellationToken>()).Returns(new SheetPrecheckResult(_target, []));

    private void AssertNoWrites()
    {
        _excel.DidNotReceiveWithAnyArgs().Write(default!, default!);
        _sheet.DidNotReceiveWithAnyArgs().WriteAsync(default!, default!, Ct);
    }
}
