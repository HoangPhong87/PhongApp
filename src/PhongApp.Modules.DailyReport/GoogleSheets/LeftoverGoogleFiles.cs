using System.IO;
using Microsoft.Extensions.Logging;
using PhongApp.Core.Settings;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>
/// Deletes <c>google-client.dat</c> (the imported OAuth client) and <c>google-token.dat</c> (the sign-in token),
/// both DPAPI-encrypted, that versions before 1.1.0 kept in <see cref="IAppPaths.RoamingDir"/>.
/// </summary>
public sealed partial class LeftoverGoogleFiles(IAppPaths paths, ILogger<LeftoverGoogleFiles> logger) : ILeftoverGoogleFiles
{
    private static readonly string[] _fileNames = ["google-client.dat", "google-token.dat"];

    // 🟡 Intent: Impact analysis M2 — the app no longer signs in to Google, so the old secrets are removed at startup.
    //    Only these two exact names are touched; a file that cannot be deleted now is tried again at the next start.
    public int Delete()
    {
        var deleted = 0;
        foreach (var name in _fileNames)
        {
            var path = Path.Combine(paths.RoamingDir, name);
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                File.Delete(path);
                deleted++;
                LogDeleted(logger, name);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogNotDeleted(logger, name, ex);
            }
        }

        return deleted;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted leftover Google file {FileName}")]
    private static partial void LogDeleted(ILogger logger, string fileName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not delete leftover Google file {FileName}")]
    private static partial void LogNotDeleted(ILogger logger, string fileName, Exception exception);
}
