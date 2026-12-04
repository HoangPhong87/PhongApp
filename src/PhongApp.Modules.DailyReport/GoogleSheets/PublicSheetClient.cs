using System.Globalization;
using System.Text.RegularExpressions;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>
/// <see cref="ISheetsApiClient"/> for a Google Sheet that anyone with the link can edit: reads the public CSV export,
/// writes by typing in a browser without signing in, then reads the CSV again to confirm the write.
/// </summary>
public sealed partial class PublicSheetClient : ISheetsApiClient
{
    /// <summary>How many times the CSV is read after typing before the write counts as unconfirmed.</summary>
    internal const int ConfirmAttempts = 5;

    private static readonly TimeSpan _confirmDelay = TimeSpan.FromSeconds(2);

    private readonly IPublicSheetReader _reader;
    private readonly ISheetCellTyper _typer;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    // 🔵 Intent: User decision "Tích hợp vào app" (Playwright spike): no Google sign-in at all.
    public PublicSheetClient(IPublicSheetReader reader, ISheetCellTyper typer)
        : this(reader, typer, Task.Delay)
    {
    }

    internal PublicSheetClient(IPublicSheetReader reader, ISheetCellTyper typer, Func<TimeSpan, CancellationToken, Task> delay)
    {
        _reader = reader;
        _typer = typer;
        _delay = delay;
    }

    public async Task<IReadOnlyList<string>> GetSheetTitlesAsync(string spreadsheetId, CancellationToken ct) =>
        [.. (await _reader.GetTabsAsync(spreadsheetId, ct)).Select(t => t.Title)];

    // 🟡 Intent: Same answers as values.batchGet (ROWS): a row range is one row, a column range one cell per row.
    //    Each tab is downloaded once per call.
    public async Task<IReadOnlyList<SheetValues>> BatchGetFormattedAsync(string spreadsheetId, IReadOnlyList<string> rangesA1, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rangesA1);
        var tabs = await _reader.GetTabsAsync(spreadsheetId, ct);
        var grids = new Dictionary<string, IReadOnlyList<IReadOnlyList<string>>>(StringComparer.Ordinal);
        var result = new List<SheetValues>();
        foreach (var rangeA1 in rangesA1)
        {
            var range = ParseRange(rangeA1);
            var gid = GidOf(tabs, range.Tab);
            if (!grids.TryGetValue(gid, out var grid))
            {
                grid = await _reader.ReadTabAsync(spreadsheetId, gid, ct);
                grids[gid] = grid;
            }

            result.Add(new SheetValues(rangeA1, Slice(grid, range)));
        }

        return result;
    }

    // 🔵 Intent: Null when the cell is outside the exported grid (as the API returns no values for it).
    public async Task<string?> GetCellAsync(string spreadsheetId, string rangeA1, CancellationToken ct)
    {
        var range = ParseRange(rangeA1);
        if (range.Kind != RangeKind.Cell)
        {
            throw new ArgumentException($"'{rangeA1}' is not a single cell.", nameof(rangeA1));
        }

        var gid = GidOf(await _reader.GetTabsAsync(spreadsheetId, ct), range.Tab);
        return CellOf(await _reader.ReadTabAsync(spreadsheetId, gid, ct), range.Column, range.Row);
    }

    // 🔵 Intent: PRD F7 "never overwrite" + "verbatim text": the typer refuses a filled cell, text that Sheets would
    //    parse (formula, number, date) gets a leading apostrophe, and the write only counts once the CSV shows it.
    public async Task UpdateCellRawAsync(string spreadsheetId, string rangeA1, string text, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(text);
        var range = ParseRange(rangeA1);
        if (range.Kind != RangeKind.Cell)
        {
            throw new ArgumentException($"'{rangeA1}' is not a single cell.", nameof(rangeA1));
        }

        var gid = GidOf(await _reader.GetTabsAsync(spreadsheetId, ct), range.Tab);
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        var cell = A1Notation.Cell(range.Column, range.Row);
        if (!await _typer.TypeIntoEmptyCellAsync(spreadsheetId, gid, cell, AsLiteral(normalized), ct))
        {
            throw new SheetsApiException(SheetsApiErrorKind.Unknown, $"Cell {cell} was not empty in the browser; nothing was typed.");
        }

        for (var attempt = 1; attempt <= ConfirmAttempts; attempt++)
        {
            var value = CellOf(await _reader.ReadTabAsync(spreadsheetId, gid, ct), range.Column, range.Row);
            if (Same(value, normalized))
            {
                return;
            }

            if (attempt < ConfirmAttempts)
            {
                await _delay(_confirmDelay, ct);
            }
        }

        throw new SheetsApiException(SheetsApiErrorKind.Unknown, $"Typed into {cell} but the public CSV does not show the text.");
    }

    private static bool Same(string? actual, string expected) =>
        string.Equals((actual ?? "").TrimEnd(), expected.TrimEnd(), StringComparison.Ordinal);

    // 🟡 Intent: Typing behaves like USER_ENTERED; an apostrophe keeps text that looks like a formula, number,
    //    date or boolean as plain text (the apostrophe itself is not stored).
    private static string AsLiteral(string text) =>
        text.Length > 0 && ("=+-@'".Contains(text[0], StringComparison.Ordinal) || LooksLikeValue(text)) ? "'" + text : text;

    private static bool LooksLikeValue(string text) =>
        !text.Contains('\n', StringComparison.Ordinal)
        && (ValuePattern().IsMatch(text.Trim())
            || bool.TryParse(text.Trim(), out _));

    private static string GidOf(IReadOnlyList<PublicSheetTab> tabs, string title) =>
        tabs.FirstOrDefault(t => string.Equals(t.Title, title, StringComparison.Ordinal))?.Gid
        ?? throw new SheetsApiException(SheetsApiErrorKind.NotFound, "Tab not found in the spreadsheet.");

    private static string? CellOf(IReadOnlyList<IReadOnlyList<string>> grid, int column, int row) =>
        row <= grid.Count && column <= grid[row - 1].Count ? grid[row - 1][column - 1] : null;

    private static IReadOnlyList<IReadOnlyList<string>> Slice(IReadOnlyList<IReadOnlyList<string>> grid, SheetRange range) => range.Kind switch
    {
        RangeKind.Row => range.Row <= grid.Count ? [grid[range.Row - 1]] : [],
        RangeKind.Column => [.. grid.Select(r => (IReadOnlyList<string>)[range.Column <= r.Count ? r[range.Column - 1] : ""])],
        _ => CellOf(grid, range.Column, range.Row) is { } value ? [[value]] : [],
    };

    // 🟡 Intent: Ranges come from GoogleSheetWriter: 'Tab'!3:3, 'Tab'!B:B or 'Tab'!F12 (quotes doubled inside).
    private static SheetRange ParseRange(string rangeA1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rangeA1);
        var match = RangePattern().Match(rangeA1);
        if (!match.Success)
        {
            throw new ArgumentException($"Unsupported range '{rangeA1}'.", nameof(rangeA1));
        }

        var tab = match.Groups["tab"].Value.Replace("''", "'", StringComparison.Ordinal);
        if (match.Groups["row"].Success)
        {
            return new SheetRange(tab, RangeKind.Row, 0, int.Parse(match.Groups["row"].Value, CultureInfo.InvariantCulture));
        }

        if (match.Groups["col"].Success)
        {
            return new SheetRange(tab, RangeKind.Column, A1Notation.ColumnIndex(match.Groups["col"].Value), 0);
        }

        return A1Notation.TryParseCell(match.Groups["cell"].Value, out var column, out var row)
            ? new SheetRange(tab, RangeKind.Cell, column, row)
            : throw new ArgumentException($"Unsupported range '{rangeA1}'.", nameof(rangeA1));
    }

    [GeneratedRegex(@"^'(?<tab>(?:[^']|'')*)'!(?:(?<row>[1-9]\d*):\k<row>|(?<col>[A-Za-z]{1,3}):\k<col>|(?<cell>[A-Za-z]{1,3}[1-9]\d*))$")]
    private static partial Regex RangePattern();

    [GeneratedRegex(@"^[\d\s.,/:%$¥€+-]+$")]
    private static partial Regex ValuePattern();

    private enum RangeKind
    {
        Row,
        Column,
        Cell,
    }

    private sealed record SheetRange(string Tab, RangeKind Kind, int Column, int Row);
}
