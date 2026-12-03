namespace PhongApp.Core.Settings;

/// <summary>Well-known per-user folders and files of PhongApp.</summary>
public interface IAppPaths
{
    /// <summary>%AppData%\PhongApp — settings and state (roams with the user).</summary>
    string RoamingDir { get; }

    /// <summary>%LocalAppData%\PhongApp — logs and backups (machine-local).</summary>
    string LocalDir { get; }

    /// <summary>RoamingDir\settings.json</summary>
    string SettingsFile { get; }

    /// <summary>RoamingDir\state.json</summary>
    string StateFile { get; }

    /// <summary>LocalDir\logs</summary>
    string LogsDir { get; }

    /// <summary>LocalDir\backups</summary>
    string BackupsDir { get; }
}
