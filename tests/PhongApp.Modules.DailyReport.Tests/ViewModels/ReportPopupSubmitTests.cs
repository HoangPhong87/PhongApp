using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Submit;
using PhongApp.Modules.DailyReport.ViewModels;

namespace PhongApp.Modules.DailyReport.Tests.ViewModels;

public sealed class ReportPopupSubmitTests
{
    private static readonly DateOnly _dec03 = new(2026, 12, 3);

    private readonly IDailyReportSettingsAccessor _settings = Substitute.For<IDailyReportSettingsAccessor>();
    private readonly IDailyReportSubmitter _submitter = Substitute.For<IDailyReportSubmitter>();
    private readonly IReportDraftStore _drafts = Substitute.For<IReportDraftStore>();
    private readonly IClipboard _clipboard = Substitute.For<IClipboard>();
    private readonly IUserNotifier _notifier = Substitute.For<IUserNotifier>();
    private readonly ReportPopupViewModel _vm;

    public ReportPopupSubmitTests()
    {
        _settings.Load().Returns(new DailyReportSettings());
        _vm = new ReportPopupViewModel(
            new ReportFormatter(),
            _settings,
            _submitter,
            _drafts,
            _clipboard,
            _notifier,
            Substitute.For<IGoogleAuthService>(),
            Substitute.For<IFileDialogService>(),
            NullLogger<ReportPopupViewModel>.Instance);

        // Sign-in prompts are covered by ReportPopupSignInTests; here they are declined at once.
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ReportPopupViewModel.SignIn))
            {
                _vm.SignIn?.LaterCommand.Execute(null);
            }
        };
        _vm.Initialize(_dec03);
        _vm.Rows[0].Ticket = "#282511";
        _vm.Rows[0].HoursText = "4";
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Submit_Pending_IsSubmittingAndCannotSubmit()
    {
        var pending = new TaskCompletionSource<SubmitResult>();
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(pending.Task);

        var running = _vm.SubmitCommand.ExecuteAsync(null);

        Assert.True(_vm.IsSubmitting);
        Assert.False(_vm.SubmitCommand.CanExecute(null));
        pending.SetResult(Success());
        await running;
        Assert.False(_vm.IsSubmitting);
    }

    [Fact]
    public async Task Submit_Success_NotifiesClearsDraftAndCloses()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(Success());
        var closed = 0;
        _vm.CloseRequested += (_, _) => closed++;

        await _vm.SubmitCommand.ExecuteAsync(null);

        _notifier.Received(1).ShowInfo(Arg.Any<string>(), "Đã gửi báo cáo ngày 12/03");
        _drafts.Received(1).Clear();
        Assert.Equal(1, closed);
        Assert.Null(_vm.Result);
    }

    [Fact]
    public async Task Submit_PrecheckFailed_ShowsResultAndKeepsRows()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(PrecheckFailed(
            new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.TabNotFound, "tab"),
            new PrecheckIssue(IssueTarget.Excel, PrecheckIssueCode.ExcelCellNotEmpty, "excel")));
        var closed = 0;
        _vm.CloseRequested += (_, _) => closed++;

        await _vm.SubmitCommand.ExecuteAsync(null);

        var result = Assert.IsType<SubmitResultViewModel>(_vm.Result);
        Assert.Equal("Chưa gửi được báo cáo", result.Heading);
        Assert.StartsWith("Không có nơi nào bị ghi", result.Summary, StringComparison.Ordinal);
        Assert.Equal(["Google Sheet", "Excel"], result.Groups.Select(g => g.Header));
        Assert.Equal("#282511", Assert.Single(_vm.Rows).Ticket);
        Assert.Equal(0, closed);
        _drafts.DidNotReceive().Clear();
    }

    [Fact]
    public async Task Submit_PartiallyWritten_RetrySheetText()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(Partial(TargetStatus.Failed));

        await _vm.SubmitCommand.ExecuteAsync(null);

        Assert.Equal("Excel: ✓ đã ghi / Sheet: ✗ lỗi", _vm.Result!.Summary);
        Assert.Equal("Thử lại phần Sheet", _vm.Result.RetryText);
    }

    [Fact]
    public async Task Copy_OnResult_UsesClipboardText()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(
            PrecheckFailed(new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.TabNotFound, "tab")) with { ClipboardText = "copy me" });
        await _vm.SubmitCommand.ExecuteAsync(null);

        _vm.Result!.CopyCommand.Execute(null);

        _clipboard.Received(1).SetText("copy me");
    }

    [Fact]
    public async Task Retry_AfterPrecheckFailed_SubmitsSameReportAgain()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(
            PrecheckFailed(new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.TabNotFound, "tab")),
            Success());
        await _vm.SubmitCommand.ExecuteAsync(null);

        await _vm.Result!.RetryCommand.ExecuteAsync(null);

        await _submitter.Received(2).SubmitAsync(
            Arg.Is<DailyReportData>(d => d.Date == _dec03 && d.Entries.Single().Ticket == "#282511" && d.Entries.Single().Hours == 4m),
            Arg.Any<CancellationToken>());
        Assert.Null(_vm.Result);
        _drafts.Received(1).Clear();
    }

    [Fact]
    public async Task Retry_AfterPartiallyWritten_RetriesFailedPart()
    {
        var partial = Partial(TargetStatus.Failed);
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(partial);
        _submitter.RetryFailedAsync(default!, default!, Ct).ReturnsForAnyArgs(Success());
        await _vm.SubmitCommand.ExecuteAsync(null);

        await _vm.Result!.RetryCommand.ExecuteAsync(null);

        await _submitter.Received(1).RetryFailedAsync(
            partial, Arg.Is<DailyReportData>(d => d.Date == _dec03), Arg.Any<CancellationToken>());
        await _submitter.Received(1).SubmitAsync(Arg.Any<DailyReportData>(), Arg.Any<CancellationToken>());
        Assert.Null(_vm.Result);
    }

    [Fact]
    public async Task Retry_StillFailing_ReplacesResult()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(Partial(TargetStatus.Failed));
        _submitter.RetryFailedAsync(default!, default!, Ct).ReturnsForAnyArgs(Partial(TargetStatus.Failed));
        await _vm.SubmitCommand.ExecuteAsync(null);
        var first = _vm.Result;

        await _vm.Result!.RetryCommand.ExecuteAsync(null);

        Assert.NotNull(_vm.Result);
        Assert.NotSame(first, _vm.Result);
    }

    [Fact]
    public async Task ExcelOnly_GoogleNotSignedIn_WritesExcelAndShowsPartialResult()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(
            PrecheckFailed(new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.GoogleNotSignedIn, "chưa đăng nhập")));
        _submitter.SubmitExcelOnlyAsync(default!, Ct).ReturnsForAnyArgs(Partial(TargetStatus.NotAttempted));
        await _vm.SubmitCommand.ExecuteAsync(null);
        Assert.True(_vm.Result!.CanExcelOnly);

        await _vm.Result.ExcelOnlyCommand.ExecuteAsync(null);

        await _submitter.Received(1).SubmitExcelOnlyAsync(Arg.Is<DailyReportData>(d => d.Date == _dec03), Arg.Any<CancellationToken>());
        Assert.Equal("Excel: ✓ đã ghi / Sheet: — chưa ghi", _vm.Result!.Summary);
        Assert.Equal("Thử lại phần Sheet", _vm.Result.RetryText);
        Assert.False(_vm.Result.CanExcelOnly);
    }

    [Fact]
    public async Task ExcelOnly_LayoutIssue_NotOffered()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(PrecheckFailed(
            new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.GoogleNotSignedIn, "a"),
            new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.TabNotFound, "b")));

        await _vm.SubmitCommand.ExecuteAsync(null);

        Assert.False(_vm.Result!.CanExcelOnly);
    }

    [Fact]
    public async Task CloseResult_ClearsResultAndKeepsPopup()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(
            PrecheckFailed(new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.TabNotFound, "tab")));
        var closed = 0;
        _vm.CloseRequested += (_, _) => closed++;
        await _vm.SubmitCommand.ExecuteAsync(null);

        _vm.Result!.CloseCommand.Execute(null);

        Assert.Null(_vm.Result);
        Assert.Equal(0, closed);
        Assert.Equal("#282511", Assert.Single(_vm.Rows).Ticket);
    }

    [Fact]
    public async Task Submit_UnexpectedException_ShowsErrorAndStaysOpen()
    {
        _submitter.SubmitAsync(default!, Ct).ThrowsAsyncForAnyArgs(new InvalidOperationException("boom"));
        var closed = 0;
        _vm.CloseRequested += (_, _) => closed++;

        await _vm.SubmitCommand.ExecuteAsync(null);

        _notifier.Received(1).ShowError(Arg.Any<string>(), Arg.Is<string>(m => m.Contains("boom", StringComparison.Ordinal)));
        Assert.Equal(0, closed);
        Assert.Null(_vm.Result);
        Assert.False(_vm.IsSubmitting);
    }

    [Fact]
    public async Task Retry_UnexpectedException_KeepsResult()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(
            Task.FromResult(PrecheckFailed(new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.TabNotFound, "tab"))),
            Task.FromException<SubmitResult>(new InvalidOperationException("boom")));
        await _vm.SubmitCommand.ExecuteAsync(null);
        var first = _vm.Result;

        await _vm.Result!.RetryCommand.ExecuteAsync(null);

        Assert.Same(first, _vm.Result);
        _notifier.Received(1).ShowError(Arg.Any<string>(), Arg.Any<string>());
    }

    private static SubmitResult Success() =>
        new(SubmitOutcome.Success, TargetStatus.Written, TargetStatus.Written, [], "");

    private static SubmitResult PrecheckFailed(params PrecheckIssue[] issues) =>
        new(SubmitOutcome.PrecheckFailed, TargetStatus.NotAttempted, TargetStatus.NotAttempted, issues, "")
        { RemainingTargets = SubmitTargets.Both };

    private static SubmitResult Partial(TargetStatus sheet) =>
        new(SubmitOutcome.PartiallyWritten,
            TargetStatus.Written,
            sheet,
            sheet == TargetStatus.Failed ? [new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.GoogleNetworkError, "net")] : [],
            "")
        { RemainingTargets = SubmitTargets.Sheet };
}
