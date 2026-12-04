namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>Copies a timesheet into the backups folder before it is modified.</summary>
public interface IExcelBackupService
{
    /// <summary>
    /// Copies <paramref name="filePath"/> to BackupsDir as {name}_{yyyyMMdd_HHmmss}{ext}, keeps the 10 newest backups
    /// of that file and returns the backup path. Throws <see cref="System.IO.FileNotFoundException"/> if the source is missing.
    /// </summary>
    string Backup(string filePath);
}
