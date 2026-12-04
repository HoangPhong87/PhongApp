using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>Default <see cref="IExcelFileLocator"/>.</summary>
public sealed partial class ExcelFileLocator : IExcelFileLocator
{
    // 🔵 Intent: {format} parts are date formats of the report day (same rule as the settings validator), so
    //    {yyyy}, {yyyyMM} and {MM} all work. 🟡 Environment variables are expanded in the folder only.
    public string ResolveFilePath(DateOnly day, ExcelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var folderSetting = settings.Folder?.Trim();
        if (string.IsNullOrEmpty(folderSetting))
        {
            throw new ArgumentException("The Excel folder is not configured.", nameof(settings));
        }

        var patternSetting = settings.FileNamePattern?.Trim();
        if (string.IsNullOrEmpty(patternSetting))
        {
            throw new ArgumentException("The Excel file name pattern is not configured.", nameof(settings));
        }

        var folder = FillDate(Environment.ExpandEnvironmentVariables(folderSetting), day);
        if (folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
        {
            throw new ArgumentException($"The Excel folder contains invalid characters: {folder}", nameof(settings));
        }

        var fileName = FillDate(patternSetting, day);
        if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException($"The Excel file name contains invalid characters: {fileName}", nameof(settings));
        }

        return Path.Combine(folder, fileName);
    }

    private static string FillDate(string text, DateOnly day)
    {
        try
        {
            return Placeholder().Replace(text, m => day.ToString(m.Groups[1].Value, CultureInfo.InvariantCulture));
        }
        catch (FormatException ex)
        {
            throw new ArgumentException($"Invalid date format in \"{text}\".", nameof(text), ex);
        }
    }

    [GeneratedRegex(@"\{([^{}]+)\}")]
    private static partial Regex Placeholder();
}
