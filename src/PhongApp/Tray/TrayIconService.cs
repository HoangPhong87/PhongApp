using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using H.NotifyIcon;
using PhongApp.Core.Modules;

namespace PhongApp.Tray;

/// <summary>Tray icon with menu: "Mở PhongApp", module commands, separator, "Thoát".</summary>
public sealed class TrayIconService : IDisposable
{
    private static readonly Uri _iconUri = new("pack://application:,,,/Assets/phongapp.ico", UriKind.Absolute);

    private readonly TaskbarIcon _icon;

    // 🔵 Intent: H.NotifyIcon TaskbarIcon created in code + ForceCreate (task 008). 🟡 Efficiency Mode stays off so
    //    the reminder timer is not throttled.
    public TrayIconService(string toolTip, Action open, Action exit, IEnumerable<ModuleCommand> moduleCommands)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(exit);
        ArgumentNullException.ThrowIfNull(moduleCommands);

        var menu = new ContextMenu();
        menu.Items.Add(CreateItem("Mở PhongApp", open, isDefault: true));
        foreach (var command in moduleCommands)
        {
            menu.Items.Add(CreateItem(command.Title, command.Execute));
        }

        menu.Items.Add(new Separator());
        menu.Items.Add(CreateItem("Thoát", exit));

        _icon = new TaskbarIcon
        {
            ToolTipText = toolTip,
            IconSource = new BitmapImage(_iconUri),
            ContextMenu = menu,
            NoLeftClickDelay = true,
        };
        _icon.TrayMouseDoubleClick += (_, _) => open();
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    public void Dispose() => _icon.Dispose();

    private static MenuItem CreateItem(string header, Action execute, bool isDefault = false)
    {
        var item = new MenuItem { Header = header };
        if (isDefault)
        {
            item.FontWeight = FontWeights.Bold;
        }

        item.Click += (_, _) => execute();
        return item;
    }
}
