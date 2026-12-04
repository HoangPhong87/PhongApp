using NSubstitute;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.ViewModels;

namespace PhongApp.Modules.DailyReport.Tests.ViewModels;

public sealed class SubmitResultViewModelTests
{
    private static readonly PrecheckIssue _sheetIssue = new(IssueTarget.Sheet, PrecheckIssueCode.TabNotFound, "Không tìm thấy tab");
    private static readonly PrecheckIssue _excelIssue = new(IssueTarget.Excel, PrecheckIssueCode.ExcelCellNotEmpty, "Ô giờ đã có dữ liệu");

    private readonly IClipboard _clipboard = Substitute.For<IClipboard>();

    [Fact]
    public void PrecheckFailed_HeadingSummaryAndGroupsSheetFirst()
    {
        var vm = Create(new SubmitResult(
            SubmitOutcome.PrecheckFailed, TargetStatus.NotAttempted, TargetStatus.NotAttempted, [_excelIssue, _sheetIssue], "copy"));

        Assert.Equal("Chưa gửi được báo cáo", vm.Heading);
        Assert.StartsWith("Không có nơi nào bị ghi", vm.Summary, StringComparison.Ordinal);
        Assert.Equal("Thử lại", vm.RetryText);
        Assert.Collection(
            vm.Groups,
            g =>
            {
                Assert.Equal("Google Sheet", g.Header);
                Assert.Equal(["Không tìm thấy tab"], g.Lines);
            },
            g =>
            {
                Assert.Equal("Excel", g.Header);
                Assert.Equal(["Ô giờ đã có dữ liệu"], g.Lines);
            });
    }

    [Fact]
    public void OnlySheetIssues_OneGroup()
    {
        var vm = Create(PrecheckFailed(PrecheckIssueCode.GoogleNotSignedIn));

        Assert.Equal("Google Sheet", Assert.Single(vm.Groups).Header);
    }

    [Fact]
    public void WriteFailed_NothingWritten()
    {
        var vm = Create(new SubmitResult(
            SubmitOutcome.WriteFailed, TargetStatus.Failed, TargetStatus.NotAttempted, [_excelIssue], "")
        { RemainingTargets = SubmitTargets.Both });

        Assert.Equal("Chưa gửi được báo cáo", vm.Heading);
        Assert.StartsWith("Không có nơi nào bị ghi", vm.Summary, StringComparison.Ordinal);
        Assert.Equal("Thử lại", vm.RetryText);
    }

    [Fact]
    public void PartiallyWritten_SummaryAndRetrySheet()
    {
        var vm = Create(Partial(TargetStatus.Failed));

        Assert.Equal("Đã ghi một phần", vm.Heading);
        Assert.Equal("Excel: ✓ đã ghi / Sheet: ✗ lỗi", vm.Summary);
        Assert.Equal("Thử lại phần Sheet", vm.RetryText);
    }

    [Fact]
    public void ExcelOnlyWritten_SheetNotAttempted()
    {
        var vm = Create(Partial(TargetStatus.NotAttempted));

        Assert.Equal("Excel: ✓ đã ghi / Sheet: — chưa ghi", vm.Summary);
        Assert.Equal("Thử lại phần Sheet", vm.RetryText);
    }

    [Fact]
    public void Copy_SetsClipboardText()
    {
        var vm = Create(new SubmitResult(
            SubmitOutcome.PrecheckFailed, TargetStatus.NotAttempted, TargetStatus.NotAttempted, [_sheetIssue], "nội dung"));

        vm.CopyCommand.Execute(null);

        _clipboard.Received(1).SetText("nội dung");
    }

    [Fact]
    public async Task Retry_InvokesCallbackAndIsBusyMeanwhile()
    {
        var pending = new TaskCompletionSource();
        var calls = 0;
        var vm = new SubmitResultViewModel(PrecheckFailed(PrecheckIssueCode.TabNotFound), _clipboard, _ =>
        {
            calls++;
            return pending.Task;
        });

        var running = vm.RetryCommand.ExecuteAsync(null);

        Assert.True(vm.IsBusy);
        Assert.False(vm.RetryCommand.CanExecute(null));
        pending.SetResult();
        await running;
        Assert.Equal(1, calls);
        Assert.False(vm.IsBusy);
    }

    [Theory]
    [InlineData(new[] { PrecheckIssueCode.GoogleNotSignedIn }, true)]
    [InlineData(new[] { PrecheckIssueCode.GoogleNotSignedIn, PrecheckIssueCode.TabNotFound }, false)]
    public void CanExcelOnly_FollowsPolicy(PrecheckIssueCode[] codes, bool expected)
    {
        var vm = Create(PrecheckFailed(codes), excelOnly: _ => Task.CompletedTask);

        Assert.Equal(expected, vm.CanExcelOnly);
        Assert.Equal(expected, vm.ExcelOnlyCommand.CanExecute(null));
    }

    [Fact]
    public void CanExcelOnly_GoogleAndExcelIssue_False()
    {
        var result = new SubmitResult(
            SubmitOutcome.PrecheckFailed,
            TargetStatus.NotAttempted,
            TargetStatus.NotAttempted,
            [new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.GoogleForbidden, "403"), _excelIssue],
            "");

        Assert.False(Create(result, excelOnly: _ => Task.CompletedTask).CanExcelOnly);
    }

    [Fact]
    public void CanExcelOnly_PartiallyWritten_False() =>
        Assert.False(Create(Partial(TargetStatus.Failed), excelOnly: _ => Task.CompletedTask).CanExcelOnly);

    [Fact]
    public void CanExcelOnly_NoCallback_False() =>
        Assert.False(Create(PrecheckFailed(PrecheckIssueCode.GoogleNotSignedIn)).CanExcelOnly);

    [Fact]
    public async Task ExcelOnly_InvokesCallback()
    {
        var called = false;
        var vm = Create(PrecheckFailed(PrecheckIssueCode.GoogleNetworkError), excelOnly: _ =>
        {
            called = true;
            return Task.CompletedTask;
        });

        await vm.ExcelOnlyCommand.ExecuteAsync(null);

        Assert.True(called);
    }

    [Fact]
    public void Close_RaisesCloseRequested()
    {
        var vm = Create(PrecheckFailed(PrecheckIssueCode.TabNotFound));
        var raised = 0;
        vm.CloseRequested += (_, _) => raised++;

        vm.CloseCommand.Execute(null);

        Assert.Equal(1, raised);
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        var result = PrecheckFailed(PrecheckIssueCode.TabNotFound);
        Assert.Throws<ArgumentNullException>(() => new SubmitResultViewModel(null!, _clipboard, _ => Task.CompletedTask));
        Assert.Throws<ArgumentNullException>(() => new SubmitResultViewModel(result, null!, _ => Task.CompletedTask));
        Assert.Throws<ArgumentNullException>(() => new SubmitResultViewModel(result, _clipboard, null!));
    }

    private SubmitResultViewModel Create(SubmitResult result, Func<CancellationToken, Task>? excelOnly = null) =>
        new(result, _clipboard, _ => Task.CompletedTask, excelOnly);

    private static SubmitResult PrecheckFailed(params PrecheckIssueCode[] codes) =>
        new(SubmitOutcome.PrecheckFailed,
            TargetStatus.NotAttempted,
            TargetStatus.NotAttempted,
            [.. codes.Select(c => new PrecheckIssue(IssueTarget.Sheet, c, c.ToString()))],
            "")
        { RemainingTargets = SubmitTargets.Both };

    private static SubmitResult Partial(TargetStatus sheet) =>
        new(SubmitOutcome.PartiallyWritten, TargetStatus.Written, sheet, sheet == TargetStatus.Failed ? [_sheetIssue] : [], "")
        { RemainingTargets = SubmitTargets.Sheet };
}
