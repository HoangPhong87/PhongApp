using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.GoogleSheets;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>
/// Prompt shown when a submit needs Google: import the OAuth client if missing, then sign in.
/// <see cref="Completion"/> is true after a successful sign-in and false when the user chose "Để sau".
/// </summary>
public sealed partial class GoogleSignInViewModel : ObservableObject
{
    private const string ClientFileFilter = "OAuth client (*.json)|*.json";

    private readonly IGoogleAuthService _auth;
    private readonly IFileDialogService _dialogs;
    private readonly TaskCompletionSource<bool> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // 🟡 Intent: Reads the current auth state once; it changes only through this prompt's own commands.
    public GoogleSignInViewModel(IGoogleAuthService auth, IFileDialogService dialogs)
    {
        ArgumentNullException.ThrowIfNull(auth);
        ArgumentNullException.ThrowIfNull(dialogs);
        _auth = auth;
        _dialogs = dialogs;
        HasClientSecrets = auth.HasClientSecrets;
    }

    public Task<bool> Completion => _completion.Task;

    /// <summary>Instructions for the current step (import the client file, or sign in).</summary>
    public string Message => HasClientSecrets
        ? "Cần đăng nhập Google để ghi báo cáo vào Google Sheet. Bấm \"Đăng nhập Google\", chọn tài khoản trong trình duyệt rồi bấm Cho phép (Allow). Đăng nhập xong, báo cáo sẽ được gửi lại."
        : "Cần đăng nhập Google để ghi báo cáo vào Google Sheet. Trước hết bấm \"Nhập file OAuth client...\" và chọn file client_secret_*.json (loại Desktop app), sau đó bấm \"Đăng nhập Google\".";

    public string StatusText => IsSigningIn ? "Đang chờ trình duyệt…" : "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Message))]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial bool HasClientSecrets { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand), nameof(ImportClientSecretsCommand))]
    public partial bool IsSigningIn { get; private set; }

    /// <summary>The last import or sign-in error (Vietnamese), or null.</summary>
    [ObservableProperty]
    public partial string? ErrorText { get; private set; }

    // 🔵 Intent: Same import as the settings tab; the client secret itself is never shown.
    [RelayCommand(CanExecute = nameof(CanImport))]
    private async Task ImportClientSecretsAsync(CancellationToken ct)
    {
        if (_dialogs.PickFile(ClientFileFilter, null) is not { Length: > 0 } path)
        {
            return;
        }

        var result = await _auth.ImportClientSecretsAsync(path, ct).ConfigureAwait(true);
        HasClientSecrets = _auth.HasClientSecrets;
        ErrorText = result.Success ? null : result.Message ?? "Không nhập được file OAuth client.";
    }

    private bool CanImport() => !IsSigningIn;

    private bool CanSignIn() => HasClientSecrets && !IsSigningIn;

    // 🔵 Intent: The prompt appears because Google refused the stored token (or there is none). A stored token is
    //    reused by the broker without opening the browser, so it is deleted first to force a real sign-in.
    //    🟡 A user cancel shows no error; other failures stay on the prompt so the user can retry.
    [RelayCommand(CanExecute = nameof(CanSignIn), IncludeCancelCommand = true)]
    private async Task SignInAsync(CancellationToken ct)
    {
        IsSigningIn = true;
        ErrorText = null;
        AuthOperationResult result;
        try
        {
            if (_auth.IsSignedIn)
            {
                await _auth.SignOutAsync(ct).ConfigureAwait(true);
            }

            result = await _auth.SignInAsync(ct).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            result = AuthOperationResult.Fail(AuthErrorCode.Unknown, $"Không xoá được thông tin đăng nhập cũ: {ex.Message}");
        }
        finally
        {
            IsSigningIn = false;
        }

        if (result.Success)
        {
            _completion.TrySetResult(true);
        }
        else if (result.Error != AuthErrorCode.Cancelled)
        {
            ErrorText = result.Message ?? "Đăng nhập Google thất bại.";
        }
    }

    // 🔵 Intent: "Để sau" (also the dialog's X) stops a pending browser sign-in and lets the submit show its result.
    [RelayCommand]
    private void Later()
    {
        if (SignInCommand.IsRunning)
        {
            SignInCancelCommand.Execute(null);
        }

        _completion.TrySetResult(false);
    }
}
