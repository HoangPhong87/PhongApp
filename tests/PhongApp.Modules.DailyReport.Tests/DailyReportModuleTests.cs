using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PhongApp.Core.Modules;
using PhongApp.Core.Platform;
using PhongApp.Core.Settings;
using PhongApp.Core.Time;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.Excel;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Scheduling;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Submit;
using PhongApp.Modules.DailyReport.ViewModels;
using PhongApp.Modules.DailyReport.Views;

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
    public void ConfigureServices_WithHostServices_AllResolve()
    {
        var services = HostServices();

        new DailyReportModule().ConfigureServices(services);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        Assert.IsType<DailyReportSettingsAccessor>(provider.GetRequiredService<IDailyReportSettingsAccessor>());
        Assert.IsType<ReportTimeSetting>(provider.GetRequiredService<IReportTimeSetting>());
        Assert.IsType<ReportFormatter>(provider.GetRequiredService<IReportFormatter>());
        Assert.IsType<ReportScheduler>(provider.GetRequiredService<IReportScheduler>());
        Assert.IsType<InMemoryReportDraftStore>(provider.GetRequiredService<IReportDraftStore>());
        Assert.IsType<ReportPopupLauncher>(provider.GetRequiredService<IReportPopupLauncher>());
        Assert.Same(provider.GetRequiredService<IReportScheduler>(), provider.GetRequiredService<IReportScheduler>());
        Assert.Same(provider.GetRequiredService<IReportDraftStore>(), provider.GetRequiredService<IReportDraftStore>());
        Assert.NotSame(provider.GetRequiredService<ReportPopupViewModel>(), provider.GetRequiredService<ReportPopupViewModel>());
        Assert.Same(provider.GetRequiredService<DailyReportSettingsViewModel>(), provider.GetRequiredService<DailyReportSettingsViewModel>());
        Assert.IsType<PublicSheetReader>(provider.GetRequiredService<IPublicSheetReader>());
        Assert.IsType<PlaywrightSheetCellTyper>(provider.GetRequiredService<ISheetCellTyper>());
        Assert.IsType<ExcelFileLocator>(provider.GetRequiredService<IExcelFileLocator>());
        Assert.IsType<ExcelBackupService>(provider.GetRequiredService<IExcelBackupService>());
        Assert.IsType<ExcelTimesheetWriter>(provider.GetRequiredService<IExcelTimesheetWriter>());
        Assert.IsType<PublicSheetClient>(provider.GetRequiredService<ISheetsApiClient>());
        Assert.IsType<GoogleSheetWriter>(provider.GetRequiredService<IGoogleSheetWriter>());
        Assert.IsType<DailyReportSubmitter>(provider.GetRequiredService<IDailyReportSubmitter>());
        Assert.IsType<LeftoverGoogleFiles>(provider.GetRequiredService<ILeftoverGoogleFiles>());
        Assert.NotNull(provider.GetRequiredService<ReportPopupViewModel>());
    }

    [Fact]
    public async Task OnStartedAsync_StartsSchedulerAndShowsPopupOnReminder()
    {
        var (provider, scheduler, launcher) = ProviderWithSubstitutes();
        using var _ = provider;

        await new DailyReportModule().OnStartedAsync(provider, TestContext.Current.CancellationToken);

        scheduler.Received(1).Start();
        provider.GetRequiredService<ILeftoverGoogleFiles>().Received(1).Delete();
        launcher.DidNotReceive().ShowForToday();
        scheduler.ReminderDue += Raise.Event<EventHandler<DateOnly>>(scheduler, new DateOnly(2026, 12, 3));
        launcher.Received(1).ShowForToday();
    }

    [Fact]
    public async Task OnStartedAsync_HostStopping_UnsubscribesAndShutsDownScheduler()
    {
        var (provider, scheduler, launcher) = ProviderWithSubstitutes();
        using var _ = provider;
        using var stopping = new CancellationTokenSource();

        await new DailyReportModule().OnStartedAsync(provider, stopping.Token);
        await stopping.CancelAsync();

        scheduler.Received(1).Shutdown();
        scheduler.ReminderDue += Raise.Event<EventHandler<DateOnly>>(scheduler, new DateOnly(2026, 12, 3));
        launcher.DidNotReceive().ShowForToday();
    }

    [Fact]
    public void GetTrayCommands_OneCommandThatShowsPopup()
    {
        var (provider, _, launcher) = ProviderWithSubstitutes();
        using var _ = provider;

        var command = Assert.Single(new DailyReportModule().GetTrayCommands(provider));

        Assert.Equal("Nhập báo cáo ngay", command.Title);
        command.Execute();
        launcher.Received(1).ShowForToday();
    }

    [Fact]
    public void Load_DailyReportModule_RegistersItAsIAppModule()
    {
        var services = new ServiceCollection();

        var modules = ModuleLoader.Load([typeof(DailyReportModule)], services);

        Assert.IsType<DailyReportModule>(Assert.Single(modules));
    }

    private static ServiceCollection HostServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Substitute.For<IClock>());
        var store = Substitute.For<ISettingsStore>();
        store.GetSection<DailyReportSettings>(DailyReportSettings.SectionKey).Returns(new DailyReportSettings());
        services.AddSingleton(store);
        services.AddSingleton(Substitute.For<IStateStore>());
        services.AddSingleton(Substitute.For<IAppPaths>());
        services.AddSingleton(Substitute.For<IWorkdayCalendar>());
        services.AddSingleton(Substitute.For<IPowerEvents>());
        services.AddSingleton(Substitute.For<IClipboard>());
        services.AddSingleton(Substitute.For<IUserNotifier>());
        services.AddSingleton(Substitute.For<IFileDialogService>());
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        return services;
    }

    private static (ServiceProvider Provider, IReportScheduler Scheduler, IReportPopupLauncher Launcher) ProviderWithSubstitutes()
    {
        var scheduler = Substitute.For<IReportScheduler>();
        var launcher = Substitute.For<IReportPopupLauncher>();
        var provider = new ServiceCollection()
            .AddSingleton(scheduler)
            .AddSingleton(launcher)
            .AddSingleton(Substitute.For<ILeftoverGoogleFiles>())
            .BuildServiceProvider();
        return (provider, scheduler, launcher);
    }
}
