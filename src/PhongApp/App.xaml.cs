using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PhongApp.Core.Modules;
using PhongApp.Core.Platform;
using PhongApp.Core.Settings;
using PhongApp.Core.Ui;
using PhongApp.Editions;

namespace PhongApp;

// 🟡 Intent: WPF application shell. Starts without a window (tray app, ShutdownMode=OnExplicitShutdown);
//    the main window and tray icon arrive in task 008.
public partial class App : Application
{
    private readonly IServiceProvider _services;
    private readonly IReadOnlyList<IAppModule> _modules;
    private readonly SingleInstanceGuard _guard;
    private readonly ILogger<App> _logger;
    private readonly IUserNotifier _notifier;

    public App(IServiceProvider services, IReadOnlyList<IAppModule> modules, SingleInstanceGuard guard)
    {
        _services = services;
        _modules = modules;
        _guard = guard;
        _logger = services.GetRequiredService<ILogger<App>>();
        _notifier = services.GetRequiredService<IUserNotifier>();
    }

    // 🔵 Intent: Global UI exception handler keeps the app alive in the tray; settings load errors are shown once.
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        _guard.ActivationRequested += OnActivationRequested;

        if (_services.GetRequiredService<ISettingsStore>().LoadError is { } loadError)
        {
            _notifier.ShowError("Lỗi đọc cài đặt", loadError);
        }

        _ = StartModulesAsync(_services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _guard.ActivationRequested -= OnActivationRequested;
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        base.OnExit(e);
    }

    // 🟡 Intent: One failing module must not stop the others or crash the app; failures are logged and shown.
    private async Task StartModulesAsync(CancellationToken ct)
    {
        foreach (var module in _modules)
        {
            try
            {
                await module.OnStartedAsync(_services, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // Module start-up failures are reported, never fatal.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogModuleStartFailed(_logger, ex, module.Id);
                _notifier.ShowError("Lỗi khởi động module", $"Không khởi động được \"{module.Title}\": {ex.Message}");
            }
        }
    }

    // 🟡 Intent: Placeholder until task 008 shows the main window; raised on a thread-pool thread.
    private void OnActivationRequested(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() => _notifier.ShowInfo(EditionInfo.DisplayName, "PhongApp đang chạy."));

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogUnhandledUiException(_logger, e.Exception);
        _notifier.ShowError("Lỗi không mong muốn", $"{e.Exception.Message}\n\nChi tiết đã được ghi vào file log.");
        e.Handled = true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Module {ModuleId} failed to start")]
    private static partial void LogModuleStartFailed(ILogger logger, Exception exception, string moduleId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled UI exception")]
    private static partial void LogUnhandledUiException(ILogger logger, Exception exception);
}
