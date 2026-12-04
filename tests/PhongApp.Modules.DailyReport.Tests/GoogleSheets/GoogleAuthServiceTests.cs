using System.Text;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Util.Store;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PhongApp.Core.Platform;
using PhongApp.Core.Settings;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Tests.Excel.Fixtures;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class GoogleAuthServiceTests : IDisposable
{
    private const string ValidClientJson =
        """{"installed":{"client_id":"test-id.apps.googleusercontent.com","client_secret":"test-secret","redirect_uris":["http://localhost"]}}""";

    private static readonly string[] _expectedScopes = ["https://www.googleapis.com/auth/spreadsheets", "openid", "email"];

    private readonly TempDir _temp = new();
    private readonly IAppPaths _paths = Substitute.For<IAppPaths>();
    private readonly IGoogleAuthorizationBroker _broker = Substitute.For<IGoogleAuthorizationBroker>();
    private readonly GoogleAuthService _service;
    private int _statusChanged;

    public GoogleAuthServiceTests()
    {
        _paths.RoamingDir.Returns(_temp.Combine("roaming"));
        _service = CreateService();
        _service.StatusChanged += (_, _) => _statusChanged++;
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string ClientFile => _temp.Combine("roaming", GoogleFiles.ClientFileName);

    private string TokenFile => _temp.Combine("roaming", GoogleFiles.TokenFileName);

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task ImportClientSecretsAsync_ValidInstalledClient_StoresEncrypted()
    {
        var result = await _service.ImportClientSecretsAsync(WriteJson(ValidClientJson), Ct);

        Assert.True(result.Success);
        Assert.Equal(AuthErrorCode.None, result.Error);
        Assert.True(_service.HasClientSecrets);
        Assert.Equal(1, _statusChanged);
        var bytes = await File.ReadAllBytesAsync(ClientFile, Ct);
        Assert.DoesNotContain("test-id", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
        Assert.True(CreateService().HasClientSecrets);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"web":{"client_id":"test-id","client_secret":"s"}}""")]
    [InlineData("""{"installed":{"client_id":"","client_secret":"s"}}""")]
    [InlineData("""{"installed":{"client_id":"test-id"}}""")]
    [InlineData("[]")]
    public async Task ImportClientSecretsAsync_InvalidJson_ClientSecretsInvalidAndNoFile(string json)
    {
        var result = await _service.ImportClientSecretsAsync(WriteJson(json), Ct);

        Assert.False(result.Success);
        Assert.Equal(AuthErrorCode.ClientSecretsInvalid, result.Error);
        Assert.False(string.IsNullOrWhiteSpace(result.Message));
        Assert.False(File.Exists(ClientFile));
        Assert.False(_service.HasClientSecrets);
        Assert.Equal(0, _statusChanged);
    }

    [Fact]
    public async Task ImportClientSecretsAsync_MissingFile_ClientSecretsInvalid()
    {
        var result = await _service.ImportClientSecretsAsync(_temp.Combine("nope.json"), Ct);

        Assert.Equal(AuthErrorCode.ClientSecretsInvalid, result.Error);
        Assert.False(File.Exists(ClientFile));
    }

    [Fact]
    public async Task SignInAsync_NoClientSecrets_MissingAndBrokerNotCalled()
    {
        var result = await _service.SignInAsync(Ct);

        Assert.False(result.Success);
        Assert.Equal(AuthErrorCode.ClientSecretsMissing, result.Error);
        await _broker.DidNotReceiveWithAnyArgs().AuthorizeAsync(default!, default!, default!, Ct);
    }

    [Theory]
    [InlineData("admin_policy_enforced", AuthErrorCode.AdminPolicyEnforced)]
    [InlineData("access_denied", AuthErrorCode.AccessDenied)]
    [InlineData("invalid_grant", AuthErrorCode.Unknown)]
    public async Task SignInAsync_TokenResponseError_MapsCode(string error, AuthErrorCode expected)
    {
        await ImportValidClientAsync();
        BrokerThrows(new TokenResponseException(new TokenErrorResponse { Error = error }));

        var result = await _service.SignInAsync(Ct);

        Assert.False(result.Success);
        Assert.Equal(expected, result.Error);
        Assert.False(_service.IsSignedIn);
    }

    [Fact]
    public async Task SignInAsync_AdminPolicy_MessageSaysCompanyBlocks()
    {
        await ImportValidClientAsync();
        BrokerThrows(new TokenResponseException(new TokenErrorResponse { Error = "admin_policy_enforced" }));

        var result = await _service.SignInAsync(Ct);

        Assert.Contains("công ty", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("chặn", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SignInAsync_Cancelled_Cancelled()
    {
        await ImportValidClientAsync();
        BrokerThrows(new OperationCanceledException());

        Assert.Equal(AuthErrorCode.Cancelled, (await _service.SignInAsync(Ct)).Error);
    }

    [Fact]
    public async Task SignInAsync_HttpError_Network()
    {
        await ImportValidClientAsync();
        BrokerThrows(new HttpRequestException("offline"));

        Assert.Equal(AuthErrorCode.Network, (await _service.SignInAsync(Ct)).Error);
    }

    [Fact]
    public async Task SignInAsync_UnexpectedException_Unknown()
    {
        await ImportValidClientAsync();
        BrokerThrows(new InvalidOperationException("boom"));

        Assert.Equal(AuthErrorCode.Unknown, (await _service.SignInAsync(Ct)).Error);
    }

    [Fact]
    public async Task SignInAsync_PassesExactScopesAndClientSecrets()
    {
        await ImportValidClientAsync();
        BrokerReturns(new TokenResponse { RefreshToken = "r" });

        await _service.SignInAsync(Ct);

        await _broker.Received(1).AuthorizeAsync(
            Arg.Is<ClientSecrets>(s => s.ClientId == "test-id.apps.googleusercontent.com" && s.ClientSecret == "test-secret"),
            Arg.Is<IReadOnlyList<string>>(s => s.SequenceEqual(_expectedScopes)),
            Arg.Any<IDataStore>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SignInAsync_Success_SignedInWithEmail()
    {
        await ImportValidClientAsync();
        _statusChanged = 0;
        BrokerReturns(new TokenResponse { RefreshToken = "r", IdToken = Jwt("""{"email":"user@example.com","sub":"1"}""") });

        var result = await _service.SignInAsync(Ct);

        Assert.True(result.Success);
        Assert.True(_service.IsSignedIn);
        Assert.Equal("user@example.com", _service.SignedInEmail);
        Assert.Equal(1, _statusChanged);
        Assert.True(File.Exists(TokenFile));
        var restarted = CreateService();
        Assert.True(restarted.IsSignedIn);
        Assert.Equal("user@example.com", restarted.SignedInEmail);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-jwt")]
    [InlineData("a.!!!.c")]
    public async Task SignInAsync_NoUsableIdToken_SignedInWithoutEmail(string? idToken)
    {
        await ImportValidClientAsync();
        BrokerReturns(new TokenResponse { RefreshToken = "r", IdToken = idToken });

        var result = await _service.SignInAsync(Ct);

        Assert.True(result.Success);
        Assert.True(_service.IsSignedIn);
        Assert.Null(_service.SignedInEmail);
    }

    [Fact]
    public async Task SignOutAsync_ClearsTokenAndRaises()
    {
        await ImportValidClientAsync();
        BrokerReturns(new TokenResponse { RefreshToken = "r", IdToken = Jwt("""{"email":"user@example.com"}""") });
        await _service.SignInAsync(Ct);
        _statusChanged = 0;

        await _service.SignOutAsync(Ct);

        Assert.False(_service.IsSignedIn);
        Assert.Null(_service.SignedInEmail);
        Assert.Equal(1, _statusChanged);
        Assert.False(File.Exists(TokenFile));
        Assert.True(_service.HasClientSecrets);
        Assert.False(CreateService().IsSignedIn);
    }

    [Fact]
    public async Task ImportClientSecretsAsync_DifferentClient_SignsOut()
    {
        await ImportValidClientAsync();
        BrokerReturns(new TokenResponse { RefreshToken = "r" });
        await _service.SignInAsync(Ct);

        await _service.ImportClientSecretsAsync(WriteJson(ValidClientJson.Replace("test-id", "other-id", StringComparison.Ordinal)), Ct);

        Assert.False(_service.IsSignedIn);
        Assert.False(File.Exists(TokenFile));
    }

    [Fact]
    public async Task CreateSheetsServiceAsync_NoToken_ThrowsNotSignedIn()
    {
        await ImportValidClientAsync();

        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => _service.CreateSheetsServiceAsync(Ct));

        Assert.Equal(SheetsApiErrorKind.NotSignedIn, ex.Kind);
    }

    [Fact]
    public async Task CreateSheetsServiceAsync_NoClientSecrets_ThrowsNotSignedIn()
    {
        var ex = await Assert.ThrowsAsync<SheetsApiException>(() => _service.CreateSheetsServiceAsync(Ct));

        Assert.Equal(SheetsApiErrorKind.NotSignedIn, ex.Kind);
    }

    [Fact]
    public async Task CreateSheetsServiceAsync_SignedIn_ReturnsServiceWithoutBrowser()
    {
        await ImportValidClientAsync();
        BrokerReturns(new TokenResponse { RefreshToken = "r", AccessToken = "a" });
        await _service.SignInAsync(Ct);
        _broker.ClearReceivedCalls();

        using var sheets = await _service.CreateSheetsServiceAsync(Ct);

        Assert.NotNull(sheets);
        Assert.IsType<UserCredential>(sheets.HttpClientInitializer);
        await _broker.DidNotReceiveWithAnyArgs().AuthorizeAsync(default!, default!, default!, Ct);
    }

    [Fact]
    public async Task IsSignedIn_TokenWithoutRefreshToken_False()
    {
        await ImportValidClientAsync();
        BrokerReturns(new TokenResponse { AccessToken = "a" });

        await _service.SignInAsync(Ct);

        Assert.False(_service.IsSignedIn);
    }

    [Fact]
    public void Scopes_AreSpreadsheetsOpenIdEmail() =>
        Assert.Equal(_expectedScopes, GoogleScopes.All);

    private GoogleAuthService CreateService() =>
        new(_paths, new DpapiProtector(), _broker, NullLogger<GoogleAuthService>.Instance);

    private async Task ImportValidClientAsync() =>
        Assert.True((await _service.ImportClientSecretsAsync(WriteJson(ValidClientJson), Ct)).Success);

    private string WriteJson(string json)
    {
        var path = _temp.Combine($"client_secret_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        return path;
    }

    private void BrokerThrows(Exception ex) =>
        _broker.AuthorizeAsync(default!, default!, default!, Ct).ReturnsForAnyArgs(Task.FromException<UserCredential>(ex));

    private void BrokerReturns(TokenResponse token)
    {
        // Built before configuring the broker: the UserCredential constructor calls into the flow substitute.
        var credential = new UserCredential(Substitute.For<IAuthorizationCodeFlow>(), GoogleFiles.UserKey, token);
        _broker.AuthorizeAsync(default!, default!, default!, Ct).ReturnsForAnyArgs(credential);
    }

    private static string Jwt(string payloadJson) =>
        $"eyJhbGciOiJSUzI1NiJ9.{Convert.ToBase64String(Encoding.UTF8.GetBytes(payloadJson)).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.sig";
}
