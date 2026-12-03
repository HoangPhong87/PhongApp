using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PhongApp.Core.Settings;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Tests.Settings;

public sealed class InterimReportTimeSettingTests
{
    private readonly ISettingsStore _store = Substitute.For<ISettingsStore>();

    [Fact]
    public void GetReminderTime_NoSection_ReturnsDefault1730()
    {
        _store.GetSection<Dictionary<string, JsonElement>>("dailyReport").Returns([]);

        Assert.Equal(new TimeOnly(17, 30), new InterimReportTimeSetting(_store).GetReminderTime());
    }

    [Fact]
    public void GetReminderTime_StoredValue_ReturnsIt()
    {
        _store.GetSection<Dictionary<string, JsonElement>>("dailyReport").Returns(Section(("reminderTime", "08:05")));

        Assert.Equal(new TimeOnly(8, 5), new InterimReportTimeSetting(_store).GetReminderTime());
    }

    [Theory]
    [InlineData("25:00")]
    [InlineData("abc")]
    public void GetReminderTime_InvalidStoredValue_ReturnsDefault(string stored)
    {
        _store.GetSection<Dictionary<string, JsonElement>>("dailyReport").Returns(Section(("reminderTime", stored)));

        Assert.Equal(new TimeOnly(17, 30), new InterimReportTimeSetting(_store).GetReminderTime());
    }

    [Fact]
    public void GetReminderTime_NonStringValue_ReturnsDefault()
    {
        _store.GetSection<Dictionary<string, JsonElement>>("dailyReport")
            .Returns(new Dictionary<string, JsonElement> { ["reminderTime"] = JsonSerializer.SerializeToElement(1730) });

        Assert.Equal(new TimeOnly(17, 30), new InterimReportTimeSetting(_store).GetReminderTime());
    }

    [Fact]
    public void SetReminderTime_WritesHHmmAndKeepsOtherFields()
    {
        _store.GetSection<Dictionary<string, JsonElement>>("dailyReport").Returns(Section(("userName", "keep")));

        new InterimReportTimeSetting(_store).SetReminderTime(new TimeOnly(8, 5));

        _store.Received(1).SaveSection("dailyReport", Arg.Is<Dictionary<string, JsonElement>>(d =>
            d["reminderTime"].GetString() == "08:05" && d["userName"].GetString() == "keep"));
    }

    [Fact]
    public void DailyReportModule_RegistersReportTimeSetting()
    {
        var services = new ServiceCollection();
        services.AddSingleton(_store);

        new DailyReportModule().ConfigureServices(services);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.IsType<InterimReportTimeSetting>(provider.GetRequiredService<IReportTimeSetting>());
    }

    private static Dictionary<string, JsonElement> Section(params (string Key, string Value)[] fields) =>
        fields.ToDictionary(f => f.Key, f => JsonSerializer.SerializeToElement(f.Value));
}
