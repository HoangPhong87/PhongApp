using System.IO;

namespace PhongApp.Core.Settings;

// 🟡 Intent: Root folders are injected so tests can point at a temp directory; production uses FromEnvironment().
public sealed class AppPaths(string roamingDir, string localDir) : IAppPaths
{
    private const string AppFolderName = "PhongApp";

    public string RoamingDir { get; } = roamingDir;

    public string LocalDir { get; } = localDir;

    public string SettingsFile => Path.Combine(RoamingDir, "settings.json");

    public string StateFile => Path.Combine(RoamingDir, "state.json");

    public string LogsDir => Path.Combine(LocalDir, "logs");

    public string BackupsDir => Path.Combine(LocalDir, "backups");

    // 🔵 Intent: PRD §5.2 — settings/state under %AppData%\PhongApp, logs/backups under %LocalAppData%\PhongApp.
    public static AppPaths FromEnvironment() => new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolderName),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppFolderName));
}
