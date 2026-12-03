using System.Windows;
using PhongApp.Core.Ui;

namespace PhongApp.Services;

/// <summary>MessageBox-based <see cref="IUserNotifier"/>, marshalled to the UI thread.</summary>
public sealed class WpfUserNotifier : IUserNotifier
{
    // 🟡 Intent: Callers may be on any thread (scheduler, thread pool); MessageBox must run on the dispatcher.
    public void ShowInfo(string title, string message) => Show(title, message, MessageBoxImage.Information);

    public void ShowError(string title, string message) => Show(title, message, MessageBoxImage.Error);

    private static void Show(string title, string message, MessageBoxImage image)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, image);
            return;
        }

        dispatcher.Invoke(() => MessageBox.Show(message, title, MessageBoxButton.OK, image));
    }
}
