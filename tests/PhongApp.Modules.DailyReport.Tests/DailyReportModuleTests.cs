using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PhongApp.Core.Modules;
using PhongApp.Core.Settings;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Tests;

public sealed class DailyReportModuleTests
{
    [Fact]
    public void Metadata_MatchesPlan()
    {
        var module = new DailyReportModule();

        Assert.Equal("daily-report", module.Id);
        Assert.Equal("Báo cáo hàng ngày", module.Title);
        Assert.Equal(10, module.Order);
    }

    [Fact]
    public void ConfigureServices_RegistersSettingsAccessorAndReportTime()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Substitute.For<ISettingsStore>());

        new DailyReportModule().ConfigureServices(services);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.IsType<DailyReportSettingsAccessor>(provider.GetRequiredService<IDailyReportSettingsAccessor>());
        Assert.IsType<ReportTimeSetting>(provider.GetRequiredService<IReportTimeSetting>());
    }

    [Fact]
    public async Task Stub_StartsWithoutWorkAndHasNoTrayCommands()
    {
        var module = new DailyReportModule();
        using var provider = new ServiceCollection().BuildServiceProvider();

        await module.OnStartedAsync(provider, TestContext.Current.CancellationToken);

        Assert.Empty(module.GetTrayCommands(provider));
    }

    [Fact]
    public void Load_DailyReportModule_RegistersItAsIAppModule()
    {
        var services = new ServiceCollection();

        var modules = ModuleLoader.Load([typeof(DailyReportModule)], services);

        Assert.IsType<DailyReportModule>(Assert.Single(modules));
    }
}
