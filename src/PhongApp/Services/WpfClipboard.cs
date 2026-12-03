using System.Runtime.InteropServices;
using System.Windows;

namespace PhongApp.Services;

/// <summary><see cref="Clipboard"/>-based <see cref="Core.Ui.IClipboard"/>.</summary>
public sealed class WpfClipboard : Core.Ui.IClipboard
{
    private const int MaxAttempts = 5;

    // 🟡 Intent: The clipboard is often briefly locked by another process (CLIPBRD_E_CANT_OPEN); retry a few times.
    //    Must run on the STA UI thread, so calls from other threads are marshalled.
    public void SetText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => SetText(text));
            return;
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Clipboard.SetText(text);
                return;
            }
            catch (COMException) when (attempt < MaxAttempts)
            {
                Thread.Sleep(50);
            }
        }
    }
}
