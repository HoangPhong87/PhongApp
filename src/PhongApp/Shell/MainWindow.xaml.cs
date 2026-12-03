using System.ComponentModel;
using System.Windows;

namespace PhongApp.Shell;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    /// <summary>Set by the app only when exiting; otherwise closing hides the window to the tray.</summary>
    public bool AllowClose { get; set; }

    // 🔵 Intent: Close-to-tray (task 008): X hides the window, the process keeps running.
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
        }

        base.OnClosing(e);
    }
}
