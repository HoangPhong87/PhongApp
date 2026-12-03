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
using PhongApp.Shell;
using PhongApp.Tray;

namespace PhongApp;

// 🔵 Intent: Tray application (ShutdownMode=OnExplicitShutdown): starts hidden with a tray icon; the main window is
//    shown from the tray or when a second instance is launched; only "Thoát" ends the process.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design", "CA1001:Types that own disposable fields should be disposable", Justification = "The tray icon is disposed in OnExit; WPF Application has no Dispose.")]
public partial class App : Application
{
    private readonly IServiceProvider _services;
    private readonly IReadOnlyList<IAppModule> _modules;
    private readonly SingleInstanceGuard _guard;
    private readonly ILogger<App> _logger;
    private readonly IUserNotifier _notifier;
    private MainWindow? _window;
    private MainViewModel? _mainViewModel;
    private TrayIconService? _tray;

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

        _mainViewModel = new MainViewModel(
            _modules,
            _services,
            _services.GetRequiredService<GeneralSettingsViewModel>(),
            _services.GetRequiredService<ILogger<MainViewModel>>());
        _window = new MainWindow { DataContext = _mainViewModel };
        MainWindow = _window;
        _tray = new TrayIconService(
            EditionInfo.DisplayName,
            ShowMainWindow,
            ExitApplication,
            _modules.SelectMany(m => m.GetTrayCommands(_services)));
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
        _tray?.Dispose();
        base.OnExit(e);
    }

    // 🔵 Intent: Show (reloading settings if it was hidden), restore and bring the main window to the front.
    private void ShowMainWindow()
    {
        if (_window is null || _mainViewModel is null)
        {
            return;
        }

        if (!_window.IsVisible)
        {
            _mainViewModel.Refresh();
            _window.Show();
        }

        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
        _window.Topmost = true;
        _window.Topmost = false;
        _window.Focus();
    }

    // 🔵 Intent: "Thoát" is the only real exit: allow the window to close, then shut down (host stops in Program).
    private void ExitApplication()
    {
        if (_window is not null)
        {
            _window.AllowClose = true;
            _window.Close();
        }

        Shutdown();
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

    // 🔵 Intent: A second launch brings the existing window to the front; raised on a thread-pool thread.
    private void OnActivationRequested(object? sender, EventArgs e) => Dispatcher.BeginInvoke(ShowMainWindow);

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
