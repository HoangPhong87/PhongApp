using System.Windows;
using Microsoft.Extensions.DependencyInjection;

namespace PhongApp.Core.Modules;

/// <summary>A feature module: one tab in the main window, its own services, optional tray commands.</summary>
public interface IAppModule
{
    /// <summary>Stable unique id (kebab-case), also used as the settings section key.</summary>
    string Id { get; }

    /// <summary>Tab title shown to the user (Vietnamese).</summary>
    string Title { get; }

    /// <summary>Tab and tray order; lower comes first.</summary>
    int Order { get; }

    /// <summary>Registers the module's services. Called once, before the host is built.</summary>
    void ConfigureServices(IServiceCollection services);

    /// <summary>Creates the tab content. Called on the UI thread.</summary>
    FrameworkElement CreateView(IServiceProvider services);

    /// <summary>Called once after the host has started (e.g. to start schedulers).</summary>
    Task OnStartedAsync(IServiceProvider services, CancellationToken ct);

    /// <summary>Extra tray menu items contributed by the module.</summary>
    IReadOnlyList<ModuleCommand> GetTrayCommands(IServiceProvider services);
}
