using System.Windows.Controls;
using Microsoft.Extensions.Logging;
using PhongApp.Core.Modules;
using PhongApp.Core.Settings;
using PhongApp.Editions;
using PhongApp.Settings;

namespace PhongApp.Shell;

/// <summary>Main window content: one tab per module (by Order) and the general "Cài đặt" tab last.</summary>
public sealed partial class MainViewModel
{
    private readonly GeneralSettingsViewModel _generalSettings;

    // 🔵 Intent: Tabs from modules ordered by Order, "Cài đặt" last (task 008). 🟡 A module whose view fails
    //    to build gets an error tab instead of breaking the whole window.
    public MainViewModel(
        IEnumerable<IAppModule> modules,
        IServiceProvider services,
        GeneralSettingsViewModel generalSettings,
        ILogger<MainViewModel> logger)
    {
        _generalSettings = generalSettings;
        var tabs = modules
            .OrderBy(m => m.Order)
            .Select(m => new TabItem { Header = m.Title, Content = CreateModuleView(m, services, logger) })
            .ToList();
        tabs.Add(new TabItem { Header = "Cài đặt", Content = new GeneralSettingsView { DataContext = generalSettings } });
        Tabs = tabs;
    }

    public IReadOnlyList<TabItem> Tabs { get; }

    public string WindowTitle { get; } = EditionInfo.DisplayName;

    // 🔵 Intent: Reload settings each time the window is shown, so the tab reflects the stored values.
    public void Refresh() => _generalSettings.LoadCommand.Execute(null);

    private static object CreateModuleView(IAppModule module, IServiceProvider services, ILogger logger)
    {
        try
        {
            return module.CreateView(services);
        }
#pragma warning disable CA1031 // A broken module view must not take down the shell.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogViewFailed(logger, ex, module.Id);
            return new TextBlock { Text = $"Không tải được \"{module.Title}\": {ex.Message}", Margin = new(16) };
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Module {ModuleId} failed to create its view")]
    private static partial void LogViewFailed(ILogger logger, Exception exception, string moduleId);
}
