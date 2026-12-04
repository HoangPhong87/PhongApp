using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using PhongApp.Core.Settings;
using PhongApp.Core.Time;

namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>Default <see cref="IExcelBackupService"/> writing to <see cref="IAppPaths.BackupsDir"/>.</summary>
public sealed class ExcelBackupService(IAppPaths paths, IClock clock) : IExcelBackupService
{
    /// <summary>Number of backups kept per source file name.</summary>
    public const int KeepPerFile = 10;

    // 🔵 Intent: Timestamped copy (sortable name) in BackupsDir. 🟡 A second backup in the same second gets a
    //    "_n" suffix instead of overwriting, and only backups of the same source name are pruned.
    public string Backup(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("The file to back up does not exist.", filePath);
        }

        var dir = paths.BackupsDir;
        Directory.CreateDirectory(dir);

        var name = Path.GetFileNameWithoutExtension(filePath);
        var ext = Path.GetExtension(filePath);
        var stamp = clock.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        var target = Path.Combine(dir, $"{name}_{stamp}{ext}");
        for (var n = 1; File.Exists(target); n++)
        {
            target = Path.Combine(dir, $"{name}_{stamp}_{n}{ext}");
        }

        File.Copy(filePath, target);
        Prune(dir, name, ext);
        return target;
    }

    // 🟡 Intent: Names sort chronologically, so the newest are the last in ordinal order.
    private static void Prune(string dir, string name, string ext)
    {
        var pattern = new Regex(
            $"^{Regex.Escape(name)}_[0-9]{{8}}_[0-9]{{6}}(_[0-9]+)?{Regex.Escape(ext)}$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var backups = Directory.EnumerateFiles(dir)
            .Where(f => pattern.IsMatch(Path.GetFileName(f)))
            .OrderByDescending(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
            .Skip(KeepPerFile);
        foreach (var old in backups)
        {
            File.Delete(old);
        }
    }
}
