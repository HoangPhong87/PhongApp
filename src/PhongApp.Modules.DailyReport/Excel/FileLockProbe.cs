using System.IO;

namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>Detects a file that another process (typically Excel) has open.</summary>
internal static class FileLockProbe
{
    // 🔵 Intent: Exclusive open then dispose; any sharing violation means "in use". UnauthorizedAccessException
    //    (read-only file, no permission) is not a lock and is left to the caller.
    public static bool IsLocked(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (IOException ex) when (ex is not FileNotFoundException and not DirectoryNotFoundException)
        {
            return true;
        }
    }
}
