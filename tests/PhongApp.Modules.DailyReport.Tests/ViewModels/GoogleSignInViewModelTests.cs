using NSubstitute;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.ViewModels;

namespace PhongApp.Modules.DailyReport.Tests.ViewModels;

public sealed class GoogleSignInViewModelTests
{
    private readonly IGoogleAuthService _auth = Substitute.For<IGoogleAuthService>();
    private readonly IFileDialogService _dialogs = Substitute.For<IFileDialogService>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void NoClientSecrets_CannotSignInAndAsksForFile()
    {
        var vm = new GoogleSignInViewModel(_auth, _dialogs);

        Assert.False(vm.HasClientSecrets);
        Assert.False(vm.SignInCommand.CanExecute(null));
        Assert.Contains("OAuth client", vm.Message, StringComparison.Ordinal);
        Assert.False(vm.Completion.IsCompleted);
    }

    [Fact]
    public void ClientSecrets_CanSignIn()
    {
        _auth.HasClientSecrets.Returns(true);

        var vm = new GoogleSignInViewModel(_auth, _dialogs);

        Assert.True(vm.SignInCommand.CanExecute(null));
        Assert.Contains("Đăng nhập Google", vm.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Import_Cancelled_DoesNothing()
    {
        _dialogs.PickFile(Arg.Any<string>(), Arg.Any<string?>()).Returns((string?)null);
        var vm = new GoogleSignInViewModel(_auth, _dialogs);

        await vm.ImportClientSecretsCommand.ExecuteAsync(null);

        await _auth.DidNotReceiveWithAnyArgs().ImportClientSecretsAsync(default!, Ct);
    }

    [Fact]
    public async Task Import_Success_EnablesSignIn()
    {
        _dialogs.PickFile(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"X:\client.json");
        _auth.ImportClientSecretsAsync(default!, Ct).ReturnsForAnyArgs(AuthOperationResult.Ok)
            .AndDoes(_ => _auth.HasClientSecrets.Returns(true));
        var vm = new GoogleSignInViewModel(_auth, _dialogs);

        await vm.ImportClientSecretsCommand.ExecuteAsync(null);

        await _auth.Received(1).ImportClientSecretsAsync(@"X:\client.json", Arg.Any<CancellationToken>());
        Assert.True(vm.HasClientSecrets);
        Assert.True(vm.SignInCommand.CanExecute(null));
        Assert.Null(vm.ErrorText);
    }

    [Fact]
    public async Task Import_Failure_ShowsError()
    {
        _dialogs.PickFile(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"X:\bad.json");
        _auth.ImportClientSecretsAsync(default!, Ct).ReturnsForAnyArgs(
            AuthOperationResult.Fail(AuthErrorCode.ClientSecretsInvalid, "File không hợp lệ"));
        var vm = new GoogleSignInViewModel(_auth, _dialogs);

        await vm.ImportClientSecretsCommand.ExecuteAsync(null);

        Assert.Equal("File không hợp lệ", vm.ErrorText);
        Assert.False(vm.HasClientSecrets);
    }

    [Fact]
    public async Task SignIn_Success_CompletesTrue()
    {
        _auth.HasClientSecrets.Returns(true);
        _auth.SignInAsync(Ct).ReturnsForAnyArgs(AuthOperationResult.Ok);
        var vm = new GoogleSignInViewModel(_auth, _dialogs);

        await vm.SignInCommand.ExecuteAsync(null);

        Assert.True(await vm.Completion);
        await _auth.DidNotReceiveWithAnyArgs().SignOutAsync(Ct);
    }

    [Fact]
    public async Task SignIn_ExpiredToken_SignsOutFirst()
    {
        _auth.HasClientSecrets.Returns(true);
        _auth.IsSignedIn.Returns(true);
        _auth.SignInAsync(Ct).ReturnsForAnyArgs(AuthOperationResult.Ok);
        var vm = new GoogleSignInViewModel(_auth, _dialogs);

        await vm.SignInCommand.ExecuteAsync(null);

        Received.InOrder(() =>
        {
            _auth.SignOutAsync(Arg.Any<CancellationToken>());
            _auth.SignInAsync(Arg.Any<CancellationToken>());
        });
        Assert.True(await vm.Completion);
    }

    [Fact]
    public async Task SignIn_Pending_ShowsWaitingStatus()
    {
        _auth.HasClientSecrets.Returns(true);
        var pending = new TaskCompletionSource<AuthOperationResult>();
        _auth.SignInAsync(Ct).ReturnsForAnyArgs(pending.Task);
        var vm = new GoogleSignInViewModel(_auth, _dialogs);

        var running = vm.SignInCommand.ExecuteAsync(null);

        Assert.True(vm.IsSigningIn);
        Assert.Equal("Đang chờ trình duyệt…", vm.StatusText);
        Assert.False(vm.SignInCommand.CanExecute(null));
        pending.SetResult(AuthOperationResult.Ok);
        await running;
        Assert.False(vm.IsSigningIn);
    }

    [Fact]
    public async Task SignIn_Denied_ShowsErrorAndStaysOpen()
    {
        _auth.HasClientSecrets.Returns(true);
        _auth.SignInAsync(Ct).ReturnsForAnyArgs(AuthOperationResult.Fail(AuthErrorCode.AdminPolicyEnforced, "Công ty chặn app"));
        var vm = new GoogleSignInViewModel(_auth, _dialogs);

        await vm.SignInCommand.ExecuteAsync(null);

        Assert.Equal("Công ty chặn app", vm.ErrorText);
        Assert.False(vm.Completion.IsCompleted);
    }

    [Fact]
    public async Task SignIn_CancelledByUser_NoError()
    {
        _auth.HasClientSecrets.Returns(true);
        _auth.SignInAsync(Ct).ReturnsForAnyArgs(AuthOperationResult.Fail(AuthErrorCode.Cancelled, "Đã huỷ"));
        var vm = new GoogleSignInViewModel(_auth, _dialogs);

        await vm.SignInCommand.ExecuteAsync(null);

        Assert.Null(vm.ErrorText);
        Assert.False(vm.Completion.IsCompleted);
    }

    [Fact]
    public async Task Later_CompletesFalse()
    {
        var vm = new GoogleSignInViewModel(_auth, _dialogs);

        vm.LaterCommand.Execute(null);

        Assert.False(await vm.Completion);
    }

    [Fact]
    public async Task Later_WhileSigningIn_CancelsSignIn()
    {
        _auth.HasClientSecrets.Returns(true);
        CancellationToken signInToken = default;
        _auth.SignInAsync(Ct).ReturnsForAnyArgs(ci =>
        {
            signInToken = ci.Arg<CancellationToken>();
            return Task.Delay(Timeout.Infinite, signInToken)
                .ContinueWith(_ => AuthOperationResult.Fail(AuthErrorCode.Cancelled, "Đã huỷ"), TaskScheduler.Default);
        });
        var vm = new GoogleSignInViewModel(_auth, _dialogs);
        var running = vm.SignInCommand.ExecuteAsync(null);

        vm.LaterCommand.Execute(null);
        await running;

        Assert.True(signInToken.IsCancellationRequested);
        Assert.False(await vm.Completion);
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new GoogleSignInViewModel(null!, _dialogs));
        Assert.Throws<ArgumentNullException>(() => new GoogleSignInViewModel(_auth, null!));
    }
}
