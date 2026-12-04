using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Microsoft.Extensions.Logging;
using PhongApp.Core.Platform;
using PhongApp.Core.Settings;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>
/// <see cref="IGoogleAuthService"/> with the client JSON in <c>google-client.dat</c> and the token in
/// <c>google-token.dat</c> (both DPAPI, in the roaming folder). Status is read lazily from disk and cached.
/// </summary>
public sealed partial class GoogleAuthService : IGoogleAuthService, IDisposable
{
    private const string ApplicationName = "PhongApp";

    private readonly string _clientFile;
    private readonly ISecretProtector _protector;
    private readonly IGoogleAuthorizationBroker _broker;
    private readonly ILogger<GoogleAuthService> _logger;
    private readonly DpapiDataStore _tokenStore;
    private readonly Lock _lock = new();

    private bool _loaded;
    private ClientSecrets? _secrets;
    private TokenResponse? _token;
    private string? _email;
    private GoogleAuthorizationCodeFlow? _flow;

    // 🔵 Intent: Task 020 interface; both files live in IAppPaths.RoamingDir. Nothing is read until first use.
    public GoogleAuthService(IAppPaths paths, ISecretProtector protector, IGoogleAuthorizationBroker broker, ILogger<GoogleAuthService> logger)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _protector = protector;
        _broker = broker;
        _logger = logger;
        _clientFile = Path.Combine(paths.RoamingDir, GoogleFiles.ClientFileName);
        _tokenStore = new DpapiDataStore(Path.Combine(paths.RoamingDir, GoogleFiles.TokenFileName), protector);
    }

    public event EventHandler? StatusChanged;

    public bool HasClientSecrets => Snapshot().Secrets is not null;

    // 🔵 Intent: Signed in = a stored token that can be refreshed without the browser.
    public bool IsSignedIn => !string.IsNullOrEmpty(Snapshot().Token?.RefreshToken);

    public string? SignedInEmail => IsSignedIn ? Snapshot().Email : null;

    // 🔵 Intent: Only a Desktop ("installed") client works with the loopback flow; a "web" client or anything
    //    without id/secret is rejected before anything is written. A different client invalidates the token.
    public async Task<AuthOperationResult> ImportClientSecretsAsync(string jsonFilePath, CancellationToken ct)
    {
        byte[] json;
        try
        {
            json = await File.ReadAllBytesAsync(jsonFilePath, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return Fail(AuthErrorCode.ClientSecretsInvalid, $"Không đọc được file: {jsonFilePath}");
        }

        if (ParseInstalledClient(json) is not { } secrets)
        {
            return Fail(
                AuthErrorCode.ClientSecretsInvalid,
                "File không phải OAuth client loại Desktop app (cần mục \"installed\" có client_id và client_secret).");
        }

        var previous = Snapshot().Secrets;
        try
        {
            WriteProtected(_clientFile, json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogStoreFailed(_logger, ex);
            return Fail(AuthErrorCode.Unknown, "Không lưu được file OAuth client vào thư mục cài đặt của ứng dụng.");
        }

        var clientChanged = previous is not null && previous.ClientId != secrets.ClientId;
        if (clientChanged)
        {
            await _tokenStore.ClearAsync();
        }

        lock (_lock)
        {
            _secrets = secrets;
            ResetFlow();
            if (clientChanged)
            {
                SetToken(null);
            }
        }

        LogClientImported(_logger, clientChanged);
        StatusChanged?.Invoke(this, EventArgs.Empty);
        return AuthOperationResult.Ok;
    }

    // 🔵 Intent: PRD F6 error cases become result codes; the token is stored by us too, so the status does not
    //    depend on the broker implementation. 🟡 A token without refresh_token is not a usable sign-in.
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Sign-in failures are reported as AuthErrorCode.Unknown instead of crashing the UI.")]
    public async Task<AuthOperationResult> SignInAsync(CancellationToken ct)
    {
        if (Snapshot().Secrets is not { } secrets)
        {
            return Fail(AuthErrorCode.ClientSecretsMissing, "Chưa nhập file OAuth client (client_secret_*.json). Hãy chọn file trong Cài đặt trước khi đăng nhập.");
        }

        try
        {
            var credential = await _broker.AuthorizeAsync(secrets, GoogleScopes.All, _tokenStore, ct);
            await _tokenStore.StoreAsync(GoogleFiles.UserKey, credential.Token);
            lock (_lock)
            {
                SetToken(credential.Token);
            }

            StatusChanged?.Invoke(this, EventArgs.Empty);
            if (!IsSignedIn)
            {
                return Fail(AuthErrorCode.Unknown, "Google không cấp quyền truy cập lâu dài (thiếu refresh token). Hãy đăng xuất rồi đăng nhập lại.");
            }

            LogSignedIn(_logger, SignedInEmail is not null);
            return AuthOperationResult.Ok;
        }
        catch (TokenResponseException ex)
        {
            return MapTokenError(ex);
        }
        catch (OperationCanceledException)
        {
            return Fail(AuthErrorCode.Cancelled, "Đã huỷ đăng nhập Google.");
        }
        catch (HttpRequestException ex)
        {
            return Fail(AuthErrorCode.Network, "Không kết nối được tới Google. Hãy kiểm tra mạng rồi thử lại.", ex);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return Fail(AuthErrorCode.Unknown, "Đăng nhập Google thất bại do lỗi không mong đợi. Xem log để biết chi tiết.", ex);
        }
    }

    // 🔵 Intent: Sign-out deletes the local token only; the client secrets stay so signing in again is one click.
    public async Task SignOutAsync(CancellationToken ct)
    {
        await _tokenStore.ClearAsync();
        lock (_lock)
        {
            _loaded = true;
            SetToken(null);
        }

        LogSignedOut(_logger);
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }

    // 🔵 Intent: No browser here: a UserCredential over the stored token; the flow refreshes it and saves the
    //    refreshed token back to the DPAPI store. 🟡 The flow is cached per imported client.
    public Task<SheetsService> CreateSheetsServiceAsync(CancellationToken ct)
    {
        UserCredential credential;
        lock (_lock)
        {
            var state = Snapshot();
            if (state.Secrets is null || string.IsNullOrEmpty(state.Token?.RefreshToken))
            {
                throw new SheetsApiException(SheetsApiErrorKind.NotSignedIn, "No Google client secrets or token stored.");
            }

            _flow ??= new GoogleAuthorizationCodeFlow(new GoogleAuthorizationCodeFlow.Initializer
            {
                ClientSecrets = state.Secrets,
                Scopes = GoogleScopes.All,
                DataStore = _tokenStore,
            });
            credential = new UserCredential(_flow, GoogleFiles.UserKey, state.Token);
        }

        return Task.FromResult(new SheetsService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = ApplicationName,
        }));
    }

    public void Dispose()
    {
        lock (_lock)
        {
            ResetFlow();
        }
    }

    private static ClientSecrets? ParseInstalledClient(byte[] json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("installed", out var installed)
                || installed.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var id = ReadString(installed, "client_id");
            var secret = ReadString(installed, "client_secret");
            return string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(secret)
                ? null
                : new ClientSecrets { ClientId = id.Trim(), ClientSecret = secret.Trim() };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    // 🟡 Intent: Loaded once from disk (status survives restarts, email recomputed from the stored id_token).
    //    An unreadable client file (other Windows user, corrupt) counts as "not imported".
    private (ClientSecrets? Secrets, TokenResponse? Token, string? Email) Snapshot()
    {
        lock (_lock)
        {
            if (!_loaded)
            {
                _secrets = ReadClientSecrets();
                SetToken(_tokenStore.Get<TokenResponse>(GoogleFiles.UserKey));
                _loaded = true;
            }

            return (_secrets, _token, _email);
        }
    }

    private ClientSecrets? ReadClientSecrets()
    {
        try
        {
            return File.Exists(_clientFile) ? ParseInstalledClient(_protector.Unprotect(File.ReadAllBytes(_clientFile))) : null;
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
        {
            LogStoreFailed(_logger, ex);
            return null;
        }
    }

    private void SetToken(TokenResponse? token)
    {
        _token = token;
        _email = IdTokenEmail.TryRead(token?.IdToken);
    }

    private void ResetFlow()
    {
        _flow?.Dispose();
        _flow = null;
    }

    private void WriteProtected(string path, byte[] plaintext)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        File.WriteAllBytes(temp, _protector.Protect(plaintext));
        File.Move(temp, path, overwrite: true);
    }

    // 🔵 Intent: PRD F6 — "admin_policy_enforced" means the Workspace admin blocks the app (fallback: copy the
    //    report by hand); "access_denied" means the user refused consent.
    private AuthOperationResult MapTokenError(TokenResponseException ex) => ex.Error?.Error switch
    {
        "admin_policy_enforced" => Fail(
            AuthErrorCode.AdminPolicyEnforced,
            "Công ty (quản trị Google Workspace) đang chặn ứng dụng này. Hãy nhờ quản trị viên cho phép, hoặc sao chép báo cáo và dán vào Google Sheet bằng tay."),
        "access_denied" => Fail(AuthErrorCode.AccessDenied, "Bạn đã không cấp quyền cho ứng dụng. Hãy đăng nhập lại và chọn Cho phép."),
        _ => Fail(AuthErrorCode.Unknown, "Google từ chối đăng nhập. Xem log để biết chi tiết.", ex),
    };

    private AuthOperationResult Fail(AuthErrorCode code, string message, Exception? ex = null)
    {
        LogSignInFailed(_logger, code, ex);
        return AuthOperationResult.Fail(code, message);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google auth operation failed: {Code}")]
    private static partial void LogSignInFailed(ILogger logger, AuthErrorCode code, Exception? exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read or write a Google credential file")]
    private static partial void LogStoreFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Google OAuth client imported (client changed: {ClientChanged})")]
    private static partial void LogClientImported(ILogger logger, bool clientChanged);

    [LoggerMessage(Level = LogLevel.Information, Message = "Signed in to Google (email claim available: {HasEmail})")]
    private static partial void LogSignedIn(ILogger logger, bool hasEmail);

    [LoggerMessage(Level = LogLevel.Information, Message = "Signed out of Google")]
    private static partial void LogSignedOut(ILogger logger);
}
