using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PhongApp.Core.Modules;
using PhongApp.Core.Platform;
using PhongApp.Core.Settings;
using PhongApp.Core.Time;
using PhongApp.Core.Ui;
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
        services.AddSingleton(Substitute.For<IDailyReportSubmitter>());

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
        Assert.IsType<GoogleAuthService>(provider.GetRequiredService<IGoogleAuthService>());
        Assert.IsType<GoogleAuthorizationBroker>(provider.GetRequiredService<IGoogleAuthorizationBroker>());
        Assert.Same(provider.GetRequiredService<IGoogleAuthService>(), provider.GetRequiredService<IGoogleAuthService>());
    }

    [Fact]
    public void ConfigureServices_NoSubmitter_RegistersPlaceholderSoValidationPasses()
    {
        var services = HostServices();

        new DailyReportModule().ConfigureServices(services);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.IsType<PendingReportSubmitter>(provider.GetRequiredService<IDailyReportSubmitter>());
        Assert.NotNull(provider.GetRequiredService<ReportPopupViewModel>());
    }

    [Fact]
    public void ConfigureServices_SubmitterAddedLater_Wins()
    {
        var services = HostServices();
        var real = Substitute.For<IDailyReportSubmitter>();

        new DailyReportModule().ConfigureServices(services);
        services.AddSingleton(real);

        using var provider = services.BuildServiceProvider();
        Assert.Same(real, provider.GetRequiredService<IDailyReportSubmitter>());
    }

    [Fact]
    public async Task PendingSubmitter_ReturnsPrecheckFailedWithClipboardText()
    {
        var settings = Substitute.For<IDailyReportSettingsAccessor>();
        settings.Load().Returns(new DailyReportSettings());
        var submitter = new PendingReportSubmitter(new ReportFormatter(), settings);
        var report = new DailyReportData(new DateOnly(2026, 12, 3), [new ReportEntry("#282511", 4m)]);

        var results = new[]
        {
            await submitter.SubmitAsync(report, TestContext.Current.CancellationToken),
            await submitter.SubmitExcelOnlyAsync(report, TestContext.Current.CancellationToken),
        };

        foreach (var result in results)
        {
            Assert.Equal(SubmitOutcome.PrecheckFailed, result.Outcome);
            Assert.Equal((TargetStatus.NotAttempted, TargetStatus.NotAttempted), (result.Excel, result.Sheet));
            Assert.NotEmpty(Assert.Single(result.Issues).Message);
            Assert.Contains("#282511 を対応します。", result.ClipboardText, StringComparison.Ordinal);
            Assert.Contains("#282511 — 4:00", result.ClipboardText, StringComparison.Ordinal);
        }

        var retried = await submitter.RetryFailedAsync(results[0], report, TestContext.Current.CancellationToken);
        Assert.Equal(SubmitOutcome.PrecheckFailed, retried.Outcome);
    }

    [Fact]
    public async Task OnStartedAsync_StartsSchedulerAndShowsPopupOnReminder()
    {
        var (provider, scheduler, launcher) = ProviderWithSubstitutes();
        using var _ = provider;

        await new DailyReportModule().OnStartedAsync(provider, TestContext.Current.CancellationToken);

        scheduler.Received(1).Start();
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
        services.AddSingleton(Substitute.For<ISecretProtector>());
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
            .BuildServiceProvider();
        return (provider, scheduler, launcher);
    }
}
