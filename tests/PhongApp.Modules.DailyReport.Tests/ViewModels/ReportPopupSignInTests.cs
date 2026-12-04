using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Submit;
using PhongApp.Modules.DailyReport.ViewModels;

namespace PhongApp.Modules.DailyReport.Tests.ViewModels;

public sealed class ReportPopupSignInTests
{
    private static readonly DateOnly _dec03 = new(2026, 12, 3);

    private readonly IDailyReportSettingsAccessor _settings = Substitute.For<IDailyReportSettingsAccessor>();
    private readonly IDailyReportSubmitter _submitter = Substitute.For<IDailyReportSubmitter>();
    private readonly IGoogleAuthService _auth = Substitute.For<IGoogleAuthService>();
    private readonly ReportPopupViewModel _vm;
    private int _prompts;

    public ReportPopupSignInTests()
    {
        _settings.Load().Returns(new DailyReportSettings());
        _auth.HasClientSecrets.Returns(true);
        _vm = new ReportPopupViewModel(
            new ReportFormatter(),
            _settings,
            _submitter,
            Substitute.For<IReportDraftStore>(),
            Substitute.For<IClipboard>(),
            Substitute.For<IUserNotifier>(),
            _auth,
            Substitute.For<IFileDialogService>(),
            NullLogger<ReportPopupViewModel>.Instance);
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ReportPopupViewModel.SignIn) && _vm.SignIn is not null)
            {
                _prompts++;
            }
        };
        _vm.Initialize(_dec03);
        _vm.Rows[0].Ticket = "#282511";
        _vm.Rows[0].HoursText = "4";
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Submit_NotSignedIn_PromptsThenResubmitsAfterSignIn()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(NeedsSignIn(PrecheckIssueCode.GoogleNotSignedIn), Success());
        _auth.SignInAsync(Ct).ReturnsForAnyArgs(AuthOperationResult.Ok);
        var closed = 0;
        _vm.CloseRequested += (_, _) => closed++;

        var running = _vm.SubmitCommand.ExecuteAsync(null);

        var prompt = Assert.IsType<GoogleSignInViewModel>(_vm.SignIn);
        Assert.True(_vm.IsSubmitting);
        Assert.Null(_vm.Result);
        await prompt.SignInCommand.ExecuteAsync(null);
        await running;

        await _submitter.Received(2).SubmitAsync(Arg.Is<DailyReportData>(d => d.Date == _dec03), Arg.Any<CancellationToken>());
        Assert.Null(_vm.SignIn);
        Assert.Null(_vm.Result);
        Assert.Equal(1, closed);
        Assert.False(_vm.IsSubmitting);
    }

    [Fact]
    public async Task Submit_NotSignedIn_Later_ShowsResultWithExcelOnly()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(NeedsSignIn(PrecheckIssueCode.GoogleNotSignedIn));

        var running = _vm.SubmitCommand.ExecuteAsync(null);
        _vm.SignIn!.LaterCommand.Execute(null);
        await running;

        await _submitter.Received(1).SubmitAsync(Arg.Any<DailyReportData>(), Arg.Any<CancellationToken>());
        Assert.Null(_vm.SignIn);
        Assert.True(_vm.Result!.CanExcelOnly);
    }

    [Fact]
    public async Task Retry_AuthExpiredAfterPartialWrite_PromptsThenRetriesSheetAgain()
    {
        var partial = new SubmitResult(
            SubmitOutcome.PartiallyWritten,
            TargetStatus.Written,
            TargetStatus.Failed,
            [new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.GoogleNetworkError, "net")],
            "")
        { RemainingTargets = SubmitTargets.Sheet };
        var expired = partial with { Issues = [new PrecheckIssue(IssueTarget.Sheet, PrecheckIssueCode.GoogleAuthExpired, "hết hạn")] };
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(partial);
        _submitter.RetryFailedAsync(default!, default!, Ct).ReturnsForAnyArgs(expired, Success());
        _auth.SignInAsync(Ct).ReturnsForAnyArgs(AuthOperationResult.Ok);
        await _vm.SubmitCommand.ExecuteAsync(null);
        Assert.Equal(0, _prompts);

        var running = _vm.Result!.RetryCommand.ExecuteAsync(null);
        await _vm.SignIn!.SignInCommand.ExecuteAsync(null);
        await running;

        await _submitter.Received(2).RetryFailedAsync(partial, Arg.Any<DailyReportData>(), Arg.Any<CancellationToken>());
        Assert.Equal(1, _prompts);
        Assert.Null(_vm.Result);
    }

    [Fact]
    public async Task Submit_LayoutIssue_NoPrompt()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(NeedsSignIn(PrecheckIssueCode.TabNotFound));

        await _vm.SubmitCommand.ExecuteAsync(null);

        Assert.Equal(0, _prompts);
        Assert.NotNull(_vm.Result);
    }

    [Fact]
    public async Task Submit_StillNotSignedInAfterSignIn_PromptsOnlyOnce()
    {
        _submitter.SubmitAsync(default!, Ct).ReturnsForAnyArgs(NeedsSignIn(PrecheckIssueCode.GoogleNotSignedIn));
        _auth.SignInAsync(Ct).ReturnsForAnyArgs(AuthOperationResult.Ok);

        var running = _vm.SubmitCommand.ExecuteAsync(null);
        await _vm.SignIn!.SignInCommand.ExecuteAsync(null);
        await running;

        Assert.Equal(1, _prompts);
        await _submitter.Received(2).SubmitAsync(Arg.Any<DailyReportData>(), Arg.Any<CancellationToken>());
        Assert.NotNull(_vm.Result);
    }

    private static SubmitResult Success() =>
        new(SubmitOutcome.Success, TargetStatus.Written, TargetStatus.Written, [], "");

    private static SubmitResult NeedsSignIn(PrecheckIssueCode code) =>
        new(SubmitOutcome.PrecheckFailed,
            TargetStatus.NotAttempted,
            TargetStatus.NotAttempted,
            [new PrecheckIssue(IssueTarget.Sheet, code, code.ToString())],
            "")
        { RemainingTargets = SubmitTargets.Both };
}
