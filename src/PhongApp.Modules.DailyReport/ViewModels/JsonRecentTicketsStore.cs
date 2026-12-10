using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PhongApp.Core.Settings;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary><see cref="IRecentTicketsStore"/> in %AppData%\PhongApp\daily-report-recent.json (ticket names only, no hours).</summary>
public sealed partial class JsonRecentTicketsStore(IAppPaths paths, ILogger<JsonRecentTicketsStore> logger) : IRecentTicketsStore
{
    public const string FileName = "daily-report-recent.json";

    private string FilePath => Path.Combine(paths.RoamingDir, FileName);

    // 🟡 Intent: Prefill is a convenience: a missing or corrupt file just means no prefill.
    public IReadOnlyList<RecentTicket> Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return [];
            }

            var tickets = JsonSerializer.Deserialize<List<RecentTicket>>(File.ReadAllText(FilePath), AppJson.Options) ?? [];
            return [.. tickets.Where(t => !string.IsNullOrWhiteSpace(t?.Ticket))];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            LogLoadFailed(logger, ex);
            return [];
        }
    }

    // 🟡 Intent: Written through a temp file and moved, so a crash never leaves half a file; failure only logs.
    public void Save(IReadOnlyList<RecentTicket> tickets)
    {
        ArgumentNullException.ThrowIfNull(tickets);
        var temp = FilePath + ".tmp";
        try
        {
            Directory.CreateDirectory(paths.RoamingDir);
            File.WriteAllText(temp, JsonSerializer.Serialize(tickets, AppJson.Options));
            File.Move(temp, FilePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            LogSaveFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read the recent tickets file")]
    private static partial void LogLoadFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not save the recent tickets file")]
    private static partial void LogSaveFailed(ILogger logger, Exception exception);
}
