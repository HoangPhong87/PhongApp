using System.Text.Json;
using PhongApp.Core.Settings;

namespace PhongApp.Core.Tests.Settings;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly TempAppDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    private sealed class TestSection
    {
        public TimeOnly ReminderTime { get; set; }

        public string? Name { get; set; }
    }

    [Fact]
    public void Load_NoFile_ReturnsDefaults()
    {
        var store = new JsonSettingsStore(_dir.Paths);

        Assert.Equal(1, store.Current.SchemaVersion);
        Assert.False(store.Current.General.StartWithWindows);
        Assert.Empty(store.Current.General.Holidays);
        Assert.Null(store.LoadError);
    }

    [Fact]
    public void Save_GeneralSettings_RoundTripsInNewInstance()
    {
        var store = new JsonSettingsStore(_dir.Paths);
        var holiday = new DateOnly(2026, 12, 31);

        store.Save(store.Current with
        {
            General = new GeneralSettings { StartWithWindows = true, Holidays = [holiday] },
        });

        var reloaded = new JsonSettingsStore(_dir.Paths);
        Assert.True(reloaded.Current.General.StartWithWindows);
        Assert.Equal([holiday], reloaded.Current.General.Holidays);

        var json = File.ReadAllText(_dir.Paths.SettingsFile);
        Assert.Contains("\"holidays\": [", json, StringComparison.Ordinal);
        Assert.Contains("\"2026-12-31\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_CorruptFile_ReturnsDefaultsAndQuarantinesFile()
    {
        Directory.CreateDirectory(_dir.Paths.RoamingDir);
        File.WriteAllText(_dir.Paths.SettingsFile, "{");

        var store = new JsonSettingsStore(_dir.Paths);

        Assert.Equal(1, store.Current.SchemaVersion);
        Assert.False(store.Current.General.StartWithWindows);
        Assert.NotNull(store.LoadError);
        Assert.Contains("settings.json", store.LoadError, StringComparison.Ordinal);
        Assert.False(File.Exists(_dir.Paths.SettingsFile));
        Assert.Single(Directory.GetFiles(_dir.Paths.RoamingDir, "settings.json.corrupt-*"));
    }

    [Fact]
    public void SaveSection_WritesCamelCaseHHmm_AndGetSectionRoundTrips()
    {
        var store = new JsonSettingsStore(_dir.Paths);

        store.SaveSection("dailyReport", new TestSection { ReminderTime = new TimeOnly(17, 30), Name = "x" });

        var json = File.ReadAllText(_dir.Paths.SettingsFile);
        Assert.Contains("\"reminderTime\": \"17:30\"", json, StringComparison.Ordinal);

        var reloaded = new JsonSettingsStore(_dir.Paths);
        var section = reloaded.GetSection<TestSection>("dailyReport");
        Assert.Equal(new TimeOnly(17, 30), section.ReminderTime);
        Assert.Equal("x", section.Name);
    }

    [Fact]
    public void GetSection_UnknownKey_ReturnsNewInstance()
    {
        var store = new JsonSettingsStore(_dir.Paths);

        var section = store.GetSection<TestSection>("unknown");

        Assert.Equal(default, section.ReminderTime);
        Assert.Null(section.Name);
    }

    [Fact]
    public void Save_GeneralChange_PreservesExistingModuleSection()
    {
        var store = new JsonSettingsStore(_dir.Paths);
        store.SaveSection("dailyReport", new TestSection { ReminderTime = new TimeOnly(9, 0), Name = "keep" });
        var before = JsonElement.Parse(File.ReadAllText(_dir.Paths.SettingsFile)).GetProperty("dailyReport").GetRawText();

        var reloaded = new JsonSettingsStore(_dir.Paths);
        reloaded.Save(reloaded.Current with { General = new GeneralSettings { StartWithWindows = true } });

        var after = JsonElement.Parse(File.ReadAllText(_dir.Paths.SettingsFile)).GetProperty("dailyReport").GetRawText();
        Assert.Equal(Normalize(before), Normalize(after));
        Assert.Equal("keep", new JsonSettingsStore(_dir.Paths).GetSection<TestSection>("dailyReport").Name);
    }

    [Fact]
    public void Changed_FiresOncePerSaveAndPerSaveSection()
    {
        var store = new JsonSettingsStore(_dir.Paths);
        var fired = new List<AppSettings>();
        store.Changed += (_, settings) => fired.Add(settings);

        store.Save(store.Current with { General = new GeneralSettings { StartWithWindows = true } });
        Assert.Single(fired);
        Assert.True(fired[0].General.StartWithWindows);

        store.SaveSection("dailyReport", new TestSection());
        Assert.Equal(2, fired.Count);
        Assert.Same(store.Current, fired[1]);
    }

    [Fact]
    public void Save_LeavesNoTempFileBehind()
    {
        var store = new JsonSettingsStore(_dir.Paths);

        store.Save(store.Current);

        Assert.True(File.Exists(_dir.Paths.SettingsFile));
        Assert.Empty(Directory.GetFiles(_dir.Paths.RoamingDir, "*.tmp"));
    }

    private static string Normalize(string json) =>
        JsonSerializer.Serialize(JsonElement.Parse(json));
}
