using System.Text;
using Google.Apis.Auth.OAuth2.Responses;
using PhongApp.Core.Platform;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Tests.Excel.Fixtures;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class DpapiDataStoreTests : IDisposable
{
    private readonly TempDir _temp = new();
    private readonly string _file;
    private readonly DpapiDataStore _store;

    public DpapiDataStoreTests()
    {
        _file = _temp.Combine("sub", GoogleFiles.TokenFileName);
        _store = new DpapiDataStore(_file, new DpapiProtector());
    }

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task StoreAsync_ThenGetAsync_RoundTripsEncrypted()
    {
        var token = new TokenResponse { AccessToken = "access-abc", RefreshToken = "refresh-secret-123", IdToken = "a.b.c" };

        await _store.StoreAsync("user", token);
        var loaded = await new DpapiDataStore(_file, new DpapiProtector()).GetAsync<TokenResponse>("user");

        Assert.NotNull(loaded);
        Assert.Equal("refresh-secret-123", loaded.RefreshToken);
        Assert.Equal("access-abc", loaded.AccessToken);
        Assert.Equal("a.b.c", loaded.IdToken);
        var bytes = await File.ReadAllBytesAsync(_file, TestContext.Current.CancellationToken);
        Assert.DoesNotContain("refresh-secret-123", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
        Assert.DoesNotContain("refresh-secret-123", Encoding.Unicode.GetString(bytes), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetAsync_MissingKeyOrFile_ReturnsNull()
    {
        Assert.Null(await _store.GetAsync<TokenResponse>("user"));

        await _store.StoreAsync("other", new TokenResponse { RefreshToken = "r" });

        Assert.Null(await _store.GetAsync<TokenResponse>("user"));
    }

    [Fact]
    public async Task DeleteAsync_RemovesOnlyThatKey()
    {
        await _store.StoreAsync("user", new TokenResponse { RefreshToken = "r1" });
        await _store.StoreAsync("other", new TokenResponse { RefreshToken = "r2" });

        await _store.DeleteAsync<TokenResponse>("user");

        Assert.Null(await _store.GetAsync<TokenResponse>("user"));
        Assert.Equal("r2", (await _store.GetAsync<TokenResponse>("other"))?.RefreshToken);
    }

    [Fact]
    public async Task ClearAsync_DeletesFile()
    {
        await _store.StoreAsync("user", new TokenResponse { RefreshToken = "r1" });

        await _store.ClearAsync();

        Assert.False(File.Exists(_file));
        Assert.Null(await _store.GetAsync<TokenResponse>("user"));
    }

    [Fact]
    public async Task GetAsync_CorruptFile_ReturnsNullAndStoreOverwrites()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        await File.WriteAllBytesAsync(_file, [1, 2, 3, 4], TestContext.Current.CancellationToken);

        Assert.Null(await _store.GetAsync<TokenResponse>("user"));

        await _store.StoreAsync("user", new TokenResponse { RefreshToken = "r1" });
        Assert.Equal("r1", (await _store.GetAsync<TokenResponse>("user"))?.RefreshToken);
    }

    [Fact]
    public async Task StoreAsync_EmptyKey_Throws() =>
        await Assert.ThrowsAsync<ArgumentException>(() => _store.StoreAsync(" ", new TokenResponse()));
}
