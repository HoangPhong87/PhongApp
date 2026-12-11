using System.Globalization;
using Microsoft.Extensions.Logging;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary><see cref="IGoogleSheetWriter"/> over <see cref="ISheetClient"/>; access errors become Sheet issues.</summary>
public sealed partial class GoogleSheetWriter(ISheetClient client, ILogger<GoogleSheetWriter> logger) : IGoogleSheetWriter
{
    // 🔵 Intent: PRD §5.3 call order — tab titles, then header row + name column in one read, then the
    //    target cell. Settings problems are caught before any Sheet access; date and name issues are reported together.
    public async Task<SheetPrecheckResult> PrecheckAsync(DateOnly day, SheetSettings settings, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (CheckSettings(settings, out var spreadsheetId, out var nameColumn) is { } settingsIssue)
        {
            return Fail(settingsIssue);
        }

        var tab = day.ToString(settings.TabNameFormat, CultureInfo.InvariantCulture);
        var dateText = day.ToString(settings.DateHeaderFormat, CultureInfo.InvariantCulture);
        try
        {
            var titles = await client.GetTabTitlesAsync(spreadsheetId, ct);
            if (!titles.Contains(tab, StringComparer.Ordinal))
            {
                return Fail(SheetIssueMessages.TabNotFound(tab));
            }

            var quoted = A1Notation.QuoteTab(tab);
            var letters = A1Notation.ColumnLetter(nameColumn);
            var values = await client.ReadRangesAsync(
                spreadsheetId, [$"{quoted}!{settings.HeaderRow}:{settings.HeaderRow}", $"{quoted}!{letters}:{letters}"], ct);

            var issues = new List<PrecheckIssue>();
            var column = FindDateColumn(Row(values, 0, 0), dateText, tab, settings.HeaderRow, issues);
            var row = FindNameRow(Column(values, 1), settings, letters, tab, issues);
            if (issues.Count > 0)
            {
                return Fail([.. issues]);
            }

            var target = new SheetTarget(spreadsheetId, tab, A1Notation.Cell(column, row));
            if (!string.IsNullOrEmpty(await client.GetCellAsync(spreadsheetId, target.RangeA1, ct)))
            {
                return Fail(SheetIssueMessages.CellNotEmpty(target.RangeA1));
            }

            return new SheetPrecheckResult(target, []);
        }
        catch (SheetAccessException ex)
        {
            LogAccessError(logger, ex.Kind, ex);
            return Fail(SheetIssueMessages.FromAccessError(ex.Kind));
        }
    }

    // 🔵 Intent: PRD F7 "never overwrite" — the cell is read again right before writing (someone may have typed
    //    in the meantime); the multi-line Japanese text is written verbatim.
    public async Task<SheetWriteResult> WriteAsync(SheetTarget target, string text, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            if (!string.IsNullOrEmpty(await client.GetCellAsync(target.SpreadsheetId, target.RangeA1, ct)))
            {
                return WriteFail(SheetIssueMessages.CellNotEmpty(target.RangeA1));
            }

            await client.WriteEmptyCellAsync(target.SpreadsheetId, target.RangeA1, text, ct);
            LogWritten(logger, target.RangeA1);
            return new SheetWriteResult(true, []);
        }
        catch (SheetAccessException ex)
        {
            LogAccessError(logger, ex.Kind, ex);
            return WriteFail(SheetIssueMessages.FromAccessError(ex.Kind));
        }
    }

    // 🟡 Intent: Everything the user types in Settings is validated before the first network call.
    private static PrecheckIssue? CheckSettings(SheetSettings settings, out string spreadsheetId, out int nameColumn)
    {
        spreadsheetId = "";
        nameColumn = 0;
        if (string.IsNullOrWhiteSpace(settings.SpreadsheetUrl) || string.IsNullOrWhiteSpace(settings.PersonName))
        {
            return SheetIssueMessages.NotConfigured("Chưa cấu hình Google Sheet (link và họ tên) trong Cài đặt.");
        }

        if (!SpreadsheetUrlParser.TryGetId(settings.SpreadsheetUrl, out var id))
        {
            return SheetIssueMessages.InvalidUrl();
        }

        if (!A1Notation.TryColumnIndex(settings.NameColumn?.Trim(), out nameColumn) || settings.HeaderRow < 1
            || string.IsNullOrWhiteSpace(settings.TabNameFormat) || string.IsNullOrWhiteSpace(settings.DateHeaderFormat))
        {
            return SheetIssueMessages.NotConfigured("Cài đặt bố cục Google Sheet không hợp lệ (cột tên, dòng tiêu đề, định dạng tab/ngày).");
        }

        spreadsheetId = id;
        return null;
    }

    // 🔵 Intent: Header cells are compared after Trim, ordinal; the row range starts at column A (index 0 = A).
    private static int FindDateColumn(IReadOnlyList<string> header, string dateText, string tab, int headerRow, List<PrecheckIssue> issues)
    {
        var matches = Enumerable.Range(0, header.Count).Where(i => string.Equals(header[i].Trim(), dateText, StringComparison.Ordinal)).ToList();
        if (matches.Count == 0)
        {
            issues.Add(SheetIssueMessages.DateColumnNotFound(dateText, tab, headerRow));
        }
        else if (matches.Count > 1)
        {
            issues.Add(SheetIssueMessages.DuplicateDateColumn(dateText, tab));
        }

        return matches.Count == 1 ? matches[0] + 1 : 0;
    }

    // 🔵 Intent: Names compared after Trim, ignoring case; only rows below the header row count (index 0 = row 1).
    private static int FindNameRow(List<string> names, SheetSettings settings, string letters, string tab, List<PrecheckIssue> issues)
    {
        var person = settings.PersonName.Trim();
        var matches = Enumerable.Range(0, names.Count)
            .Where(i => i + 1 > settings.HeaderRow && string.Equals(names[i].Trim(), person, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (matches.Count == 0)
        {
            issues.Add(SheetIssueMessages.NameRowNotFound(person, letters, tab));
        }
        else if (matches.Count > 1)
        {
            issues.Add(SheetIssueMessages.DuplicateNameRow(person, tab));
        }

        return matches.Count == 1 ? matches[0] + 1 : 0;
    }

    private static IReadOnlyList<string> Row(IReadOnlyList<SheetValues> values, int range, int row) =>
        values.Count > range && values[range].Rows.Count > row ? values[range].Rows[row] : [];

    private static List<string> Column(IReadOnlyList<SheetValues> values, int range) =>
        values.Count > range ? [.. values[range].Rows.Select(r => r.Count > 0 ? r[0] : "")] : [];

    private SheetPrecheckResult Fail(params PrecheckIssue[] issues)
    {
        foreach (var issue in issues)
        {
            LogIssue(logger, issue.Code, issue.CellAddress);
        }

        return new SheetPrecheckResult(null, issues);
    }

    private SheetWriteResult WriteFail(PrecheckIssue issue)
    {
        LogIssue(logger, issue.Code, issue.CellAddress);
        return new SheetWriteResult(false, [issue]);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Google Sheet issue {Code} at {CellAddress}")]
    private static partial void LogIssue(ILogger logger, PrecheckIssueCode code, string? cellAddress);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google Sheet access error {Kind}")]
    private static partial void LogAccessError(ILogger logger, SheetErrorKind kind, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Google Sheet cell {CellAddress} written")]
    private static partial void LogWritten(ILogger logger, string cellAddress);
}
