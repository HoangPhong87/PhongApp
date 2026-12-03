using PhongApp.Core.Settings;

namespace PhongApp.Core.Tests.Settings;

public sealed class JsonStateStoreTests : IDisposable
{
    private readonly TempAppDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Load_NoFile_LastReminderShownDateIsNull()
    {
        var store = new JsonStateStore(_dir.Paths);

        Assert.Null(store.Current.LastReminderShownDate);
    }

    [Fact]
    public void Save_LastReminderShownDate_RoundTripsInNewInstance()
    {
        var store = new JsonStateStore(_dir.Paths);
        var date = new DateOnly(2026, 12, 3);

        store.Save(new AppState { LastReminderShownDate = date });

        Assert.Equal(date, store.Current.LastReminderShownDate);
        Assert.Equal(date, new JsonStateStore(_dir.Paths).Current.LastReminderShownDate);
        Assert.Contains("\"lastReminderShownDate\": \"2026-12-03\"", File.ReadAllText(_dir.Paths.StateFile), StringComparison.Ordinal);
    }

    [Fact]
    public void Load_CorruptFile_ReturnsDefaults()
    {
        Directory.CreateDirectory(_dir.Paths.RoamingDir);
        File.WriteAllText(_dir.Paths.StateFile, "not json");

        var store = new JsonStateStore(_dir.Paths);

        Assert.Null(store.Current.LastReminderShownDate);
    }
}
