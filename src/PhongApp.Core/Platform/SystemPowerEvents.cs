using Microsoft.Win32;

namespace PhongApp.Core.Platform;

public sealed class SystemPowerEvents : IPowerEvents, IDisposable
{
    private bool _disposed;

    // 🔵 Intent: PRD T03 — re-check the reminder after resume, via SystemEvents.PowerModeChanged.
    public SystemPowerEvents() => SystemEvents.PowerModeChanged += OnPowerModeChanged;

    public event EventHandler? Resumed;

    // 🔵 Intent: SystemEvents is static; unsubscribe or this instance (and its listeners) leaks.
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        _disposed = true;
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            Resumed?.Invoke(this, EventArgs.Empty);
        }
    }
}
