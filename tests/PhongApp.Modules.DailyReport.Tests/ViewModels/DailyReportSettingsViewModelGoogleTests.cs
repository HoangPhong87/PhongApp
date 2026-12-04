using NSubstitute;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.ViewModels;
using PhongApp.Modules.DailyReport.Views;

namespace PhongApp.Modules.DailyReport.Tests.ViewModels;

public sealed class DailyReportSettingsViewModelGoogleTests
{
    private const string JsonFilter = "OAuth client (*.json)|*.json";

    private readonly IDailyReportSettingsAccessor _settings = Substitute.For<IDailyReportSettingsAccessor>();
    private readonly IFileDialogService _dialogs = Substitute.For<IFileDialogService>();
    private readonly IGoogleAuthService _auth = Substitute.For<IGoogleAuthService>();
    private readonly IUserNotifier _notifier = Substitute.For<IUserNotifier>();
    private readonly DailyReportSettingsViewModel _vm;

    public DailyReportSettingsViewModelGoogleTests()
    {
        _settings.Load().Returns(new DailyReportSettings());
        _vm = new DailyReportSettingsViewModel(
            _settings, new ReportFormatter(), _dialogs, Substitute.For<IReportPopupLauncher>(), _auth, _notifier);
    }

    [Fact]
    public void Load_NotSignedInNoClient_StatusAndSignInDisabled()
    {
        _vm.LoadCommand.Execute(null);

        Assert.Equal("Chưa đăng nhập", _vm.GoogleStatusText);
        Assert.False(_vm.HasClientSecrets);
        Assert.False(_vm.IsSignedIn);
        Assert.False(_vm.SignInCommand.CanExecute(null));
        Assert.False(_vm.SignOutCommand.CanExecute(null));
    }

    [Fact]
    public void Load_AlreadySignedIn_ShowsEmailAndSignOutEnabled()
    {
        SignedIn("user@example.com");

        _vm.LoadCommand.Execute(null);

        Assert.Equal("Đã đăng nhập: user@example.com", _vm.GoogleStatusText);
        Assert.True(_vm.SignOutCommand.CanExecute(null));
    }

    [Fact]
    public async Task ImportClientSecrets_DialogCancelled_NotImported()
    {
        _dialogs.PickFile(JsonFilter, null).Returns((string?)null);

        await _vm.ImportClientSecretsCommand.ExecuteAsync(null);

        await _auth.DidNotReceiveWithAnyArgs().ImportClientSecretsAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ImportClientSecrets_Success_HasClientSecretsAndSignInEnabled()
    {
        _dialogs.PickFile(JsonFilter, null).Returns(@"X:\client.json");
        _auth.ImportClientSecretsAsync(@"X:\client.json", Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _auth.HasClientSecrets.Returns(true);
            return AuthOperationResult.Ok;
        });
        _vm.LoadCommand.Execute(null);

        await _vm.ImportClientSecretsCommand.ExecuteAsync(null);

        await _auth.Received(1).ImportClientSecretsAsync(@"X:\client.json", Arg.Any<CancellationToken>());
        Assert.True(_vm.HasClientSecrets);
        Assert.True(_vm.SignInCommand.CanExecute(null));
        _notifier.DidNotReceiveWithAnyArgs().ShowError(default!, default!);
    }

    [Fact]
    public async Task ImportClientSecrets_Invalid_ShowsError()
    {
        _dialogs.PickFile(JsonFilter, null).Returns(@"X:\web.json");
        _auth.ImportClientSecretsAsync(@"X:\web.json", Arg.Any<CancellationToken>())
            .Returns(AuthOperationResult.Fail(AuthErrorCode.ClientSecretsInvalid, "File không phải OAuth client loại Desktop app"));

        await _vm.ImportClientSecretsCommand.ExecuteAsync(null);

        _notifier.Received(1).ShowError(Arg.Any<string>(), "File không phải OAuth client loại Desktop app");
        Assert.False(_vm.HasClientSecrets);
    }

    [Theory]
    [InlineData("user@example.com", "Đã đăng nhập: user@example.com")]
    [InlineData(null, "Đã đăng nhập")]
    public async Task SignIn_Success_StatusShowsEmailOrFallback(string? email, string expected)
    {
        WithClient();
        _auth.SignInAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            SignedIn(email);
            return AuthOperationResult.Ok;
        });

        await _vm.SignInCommand.ExecuteAsync(null);

        Assert.Equal(expected, _vm.GoogleStatusText);
        Assert.True(_vm.IsSignedIn);
        Assert.False(_vm.IsSigningIn);
    }

    [Fact]
    public async Task SignIn_AdminPolicy_ShowsErrorAndStaysSignedOut()
    {
        WithClient();
        _auth.SignInAsync(Arg.Any<CancellationToken>()).Returns(AuthOperationResult.Fail(
            AuthErrorCode.AdminPolicyEnforced, "Công ty (quản trị Google Workspace) đang chặn ứng dụng này."));

        await _vm.SignInCommand.ExecuteAsync(null);

        _notifier.Received(1).ShowError(Arg.Any<string>(), Arg.Is<string>(m => m.Contains("chặn", StringComparison.Ordinal)));
        Assert.Equal("Chưa đăng nhập", _vm.GoogleStatusText);
    }

    [Fact]
    public async Task SignIn_Cancelled_NoErrorDialog()
    {
        WithClient();
        _auth.SignInAsync(Arg.Any<CancellationToken>()).Returns(AuthOperationResult.Fail(AuthErrorCode.Cancelled, "Đã huỷ đăng nhập Google."));

        await _vm.SignInCommand.ExecuteAsync(null);

        _notifier.DidNotReceiveWithAnyArgs().ShowError(default!, default!);
        Assert.Equal("Chưa đăng nhập", _vm.GoogleStatusText);
    }

    [Fact]
    public async Task SignIn_Pending_SigningInStatusAndCancellable()
    {
        WithClient();
        var pending = new TaskCompletionSource<AuthOperationResult>();
        CancellationToken received = default;
        _auth.SignInAsync(Arg.Any<CancellationToken>()).Returns(call =>
        {
            received = call.Arg<CancellationToken>();
            return pending.Task;
        });

        var running = _vm.SignInCommand.ExecuteAsync(null);

        Assert.True(_vm.IsSigningIn);
        Assert.Equal("Đang chờ trình duyệt…", _vm.GoogleStatusText);
        Assert.False(_vm.SignInCommand.CanExecute(null));

        _vm.SignInCancelCommand.Execute(null);
        Assert.True(received.IsCancellationRequested);
        pending.SetResult(AuthOperationResult.Fail(AuthErrorCode.Cancelled, "Đã huỷ"));
        await running;

        Assert.False(_vm.IsSigningIn);
        Assert.Equal("Chưa đăng nhập", _vm.GoogleStatusText);
    }

    [Fact]
    public async Task SignOut_CallsServiceAndResetsStatus()
    {
        SignedIn("user@example.com");
        _vm.LoadCommand.Execute(null);
        _auth.SignOutAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _auth.IsSignedIn.Returns(false);
            _auth.SignedInEmail.Returns((string?)null);
            return Task.CompletedTask;
        });

        await _vm.SignOutCommand.ExecuteAsync(null);

        await _auth.Received(1).SignOutAsync(Arg.Any<CancellationToken>());
        Assert.Equal("Chưa đăng nhập", _vm.GoogleStatusText);
        Assert.False(_vm.IsSignedIn);
    }

    [Fact]
    public async Task SignOut_FileError_ShowsError()
    {
        SignedIn("user@example.com");
        _vm.LoadCommand.Execute(null);
        _auth.SignOutAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException(new IOException("locked")));

        await _vm.SignOutCommand.ExecuteAsync(null);

        _notifier.Received(1).ShowError(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public void StatusChanged_External_Refreshes()
    {
        _vm.LoadCommand.Execute(null);
        SignedIn("other@example.com");

        _auth.StatusChanged += Raise.Event();

        Assert.Equal("Đã đăng nhập: other@example.com", _vm.GoogleStatusText);
        Assert.True(_vm.HasClientSecrets);
    }

    private void WithClient()
    {
        _auth.HasClientSecrets.Returns(true);
        _vm.LoadCommand.Execute(null);
    }

    private void SignedIn(string? email)
    {
        _auth.HasClientSecrets.Returns(true);
        _auth.IsSignedIn.Returns(true);
        _auth.SignedInEmail.Returns(email);
    }
}
