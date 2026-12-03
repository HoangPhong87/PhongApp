using Microsoft.Win32;

namespace PhongApp.Core.Platform;

// 🟡 Intent: Key path and executable are constructor parameters so tests use a throwaway key and the Velopack
//    uninstall hook can construct it without DI (task 026).
public sealed class RegistryAutoStartService(
    string valueName,
    string executablePath,
    string runKeyPath = RegistryAutoStartService.DefaultRunKey) : IAutoStartService
{
    public const string DefaultRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // 🔵 Intent: Enabled = a value with our name exists under HKCU Run (no admin rights needed).
    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(runKeyPath);
        return key?.GetValue(valueName) is string { Length: > 0 };
    }

    // 🔵 Intent: Quote the path so Windows handles spaces (e.g. "C:\Users\A B\...\PhongApp.exe").
    public void Enable()
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            throw new InvalidOperationException("Executable path is unknown; cannot enable autostart.");
        }

        using var key = Registry.CurrentUser.CreateSubKey(runKeyPath, writable: true);
        key.SetValue(valueName, $"\"{executablePath}\"", RegistryValueKind.String);
    }

    // 🔵 Intent: Idempotent — missing key or value is fine (also called from the uninstall hook).
    public void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(runKeyPath, writable: true);
        key?.DeleteValue(valueName, throwOnMissingValue: false);
    }
}
