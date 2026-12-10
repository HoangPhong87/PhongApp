using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PhongApp.Core.Settings;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Tests.Excel.Fixtures;
using PhongApp.Modules.DailyReport.ViewModels;

namespace PhongApp.Modules.DailyReport.Tests.ViewModels;

public sealed class JsonRecentTicketsStoreTests : IDisposable
{
    private readonly TempDir _temp = new();
    private readonly JsonRecentTicketsStore _store;

    public JsonRecentTicketsStoreTests()
    {
        var paths = Substitute.For<IAppPaths>();
        paths.RoamingDir.Returns(_temp.Combine("roaming"));
        _store = new JsonRecentTicketsStore(paths, NullLogger<JsonRecentTicketsStore>.Instance);
    }

    private string FilePath => _temp.Combine("roaming", JsonRecentTicketsStore.FileName);

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Load_NoFile_Empty() => Assert.Empty(_store.Load());

    [Fact]
    public void Save_ThenLoad_RoundTripsTicketsAndActions()
    {
        RecentTicket[] tickets = [new("#1", WorkAction.Task), new("調査テーマ", WorkAction.Research)];

        _store.Save(tickets);

        Assert.Equal(tickets, _store.Load());
        Assert.Contains("\"Research\"", File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.Contains("調査テーマ", File.ReadAllText(FilePath), StringComparison.Ordinal);
    }

    [Fact]
    public void Load_CorruptFile_Empty()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{ not json");

        Assert.Empty(_store.Load());
    }

    [Fact]
    public void Save_FolderIsAFile_DoesNotThrow()
    {
        File.WriteAllText(_temp.Combine("roaming"), "x");

        _store.Save([new("#1", WorkAction.Task)]);

        Assert.Empty(_store.Load());
    }
}
