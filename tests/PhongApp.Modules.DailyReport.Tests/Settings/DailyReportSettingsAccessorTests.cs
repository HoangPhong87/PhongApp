using System.IO;
using System.Text.Json;
using PhongApp.Core.Settings;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Tests.TestSupport;

namespace PhongApp.Modules.DailyReport.Tests.Settings;

public sealed class DailyReportSettingsAccessorTests : IDisposable
{
    private readonly TempAppDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Load_NoSection_ReturnsDefaults()
    {
        var accessor = new DailyReportSettingsAccessor(new JsonSettingsStore(_dir.Paths));

        Assert.Equal(new DailyReportSettings(), accessor.Load());
    }

    [Fact]
    public void Save_ThenLoadInNewStore_RoundTripsFullRecord()
    {
        var saved = new DailyReportSettings
        {
            ReminderTime = new TimeOnly(17, 30),
            Sheet = new SheetSettings { SpreadsheetUrl = "https://docs.google.com/spreadsheets/d/FAKE-id/edit", PersonName = "{Họ tên}", HeaderRow = 2 },
            Template = "・{tickets}",
            Excel = new ExcelSettings { Folder = @"C:\Temp\x", TaskStartRow = 10, DefaultProjectName = "P" },
        };
        new DailyReportSettingsAccessor(new JsonSettingsStore(_dir.Paths)).Save(saved);

        var loaded = new DailyReportSettingsAccessor(new JsonSettingsStore(_dir.Paths)).Load();

        Assert.Equal(saved, loaded);
        var json = File.ReadAllText(_dir.Paths.SettingsFile);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal("17:30", doc.RootElement.GetProperty("dailyReport").GetProperty("reminderTime").GetString());
        Assert.Contains("を対応します。", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Save_RaisesChanged()
    {
        var accessor = new DailyReportSettingsAccessor(new JsonSettingsStore(_dir.Paths));
        var raised = 0;
        accessor.Changed += (_, _) => raised++;

        accessor.Save(new DailyReportSettings());

        Assert.Equal(1, raised);
    }

    [Fact]
    public void StoreChangedElsewhere_RaisesChanged()
    {
        var store = new JsonSettingsStore(_dir.Paths);
        var accessor = new DailyReportSettingsAccessor(store);
        var raised = 0;
        accessor.Changed += (_, _) => raised++;

        store.Save(store.Current with { General = new GeneralSettings { StartWithWindows = true } });

        Assert.Equal(1, raised);
    }

    [Fact]
    public void Load_NullNestedObjects_FallsBackToDefaults()
    {
        Directory.CreateDirectory(_dir.Paths.RoamingDir);
        File.WriteAllText(_dir.Paths.SettingsFile, """{ "dailyReport": { "sheet": null, "excel": null, "template": null, "ticketSentenceTemplate": null } }""");

        var loaded = new DailyReportSettingsAccessor(new JsonSettingsStore(_dir.Paths)).Load();

        Assert.Equal(new DailyReportSettings(), loaded);
    }

    [Fact]
    public void Load_InvalidSection_ReturnsDefaults()
    {
        Directory.CreateDirectory(_dir.Paths.RoamingDir);
        File.WriteAllText(_dir.Paths.SettingsFile, """{ "dailyReport": { "reminderTime": "25:00" } }""");

        var loaded = new DailyReportSettingsAccessor(new JsonSettingsStore(_dir.Paths)).Load();

        Assert.Equal(new TimeOnly(17, 30), loaded.ReminderTime);
    }

    [Fact]
    public void ReportTimeSetting_Set_ChangesOnlyReminderTime()
    {
        var accessor = new DailyReportSettingsAccessor(new JsonSettingsStore(_dir.Paths));
        var before = new DailyReportSettings { Sheet = new SheetSettings { PersonName = "{Họ tên}" }, Excel = new ExcelSettings { Folder = "D" } };
        accessor.Save(before);
        var reportTime = new ReportTimeSetting(accessor);

        reportTime.SetReminderTime(new TimeOnly(18, 0));

        Assert.Equal(new TimeOnly(18, 0), reportTime.GetReminderTime());
        Assert.Equal(before with { ReminderTime = new TimeOnly(18, 0) }, accessor.Load());
    }

}
