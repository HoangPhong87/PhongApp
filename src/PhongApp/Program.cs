using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PhongApp.Core.Modules;
using PhongApp.Core.Platform;
using PhongApp.Core.Settings;
using PhongApp.Editions;
using PhongApp.Hosting;
using Serilog;
using Velopack;

namespace PhongApp;

public static class Program
{
    private const string AppId = "PhongApp";

    // 🔵 Intent: Single composition root (task 007): Velopack → single instance → logging → Generic Host → modules → WPF.
    [STAThread]
    public static int Main(string[] args)
    {
        // Must be the first statement: Velopack runs install/update hooks and may exit the process here.
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ => RemoveAutoStart())
            .Run();

        if (!SingleInstanceGuard.TryAcquire(AppId, out var guard))
        {
            SingleInstanceGuard.SignalFirstInstance(AppId);
            return 0;
        }

        using (guard)
        {
            var paths = AppPaths.FromEnvironment();
            Log.Logger = LoggingSetup.CreateLogger(paths);
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
            try
            {
                Log.Information("{App} starting", EditionInfo.DisplayName);
                return Run(args, paths, guard);
            }
#pragma warning disable CA1031 // Last-chance handler: log anything that escapes and exit with an error code.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                Log.Fatal(ex, "{App} terminated unexpectedly", EditionInfo.DisplayName);
                return 1;
            }
            finally
            {
                Log.Information("{App} stopped", EditionInfo.DisplayName);
                Log.CloseAndFlush();
            }
        }
    }

    // 🟡 Intent: Content root = exe folder (autostart launches with System32 as the working directory);
    //    host is started before WPF so module services exist when the first window is created.
    private static int Run(string[] args, AppPaths paths, SingleInstanceGuard guard)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.ConfigureContainer(new DefaultServiceProviderFactory(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }));
        builder.Logging.ClearProviders();
        builder.Services.AddSerilog();
        builder.Services.AddPhongAppCore(paths);
        var modules = ModuleLoader.Load(EditionModules.Modules(), builder.Services);

        using var host = builder.Build();
        host.StartAsync().GetAwaiter().GetResult();
        try
        {
            var app = new App(host.Services, modules, guard);
            app.InitializeComponent();
            app.Run();
        }
        finally
        {
            host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        }

        return 0;
    }

    // 🔵 Intent: Uninstall must not leave a Run entry pointing at a deleted exe. Fast callbacks run before DI and
    //    logging exist, so the registry service is built directly; a failure must never block the uninstall.
    private static void RemoveAutoStart()
    {
        try
        {
            new RegistryAutoStartService(ServiceRegistration.AutoStartValueName, string.Empty).Disable();
        }
#pragma warning disable CA1031 // Best effort inside the uninstaller: there is no UI or log to report to.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e) =>
        Log.Fatal(e.ExceptionObject as Exception, "Unhandled exception (terminating: {IsTerminating})", e.IsTerminating);

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unobserved task exception");
        e.SetObserved();
    }
}
