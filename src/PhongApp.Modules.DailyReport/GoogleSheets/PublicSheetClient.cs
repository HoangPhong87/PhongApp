using System.Text.RegularExpressions;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>
/// <see cref="ISheetClient"/> for a Google Sheet that anyone with the link can edit: reads the public CSV export,
/// writes by typing in a browser without signing in, then reads the CSV again to confirm the write.
/// </summary>
public sealed partial class PublicSheetClient : ISheetClient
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

    public async Task<IReadOnlyList<string>> GetTabTitlesAsync(string spreadsheetId, CancellationToken ct) =>
        [.. (await _reader.GetTabsAsync(spreadsheetId, ct)).Select(t => t.Title)];

    // 🟡 Intent: The CSV export of the tab, as is: the caller picks the header row and name column itself.
    public async Task<IReadOnlyList<IReadOnlyList<string>>> ReadTabAsync(string spreadsheetId, string tab, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tab);
        var gid = GidOf(await _reader.GetTabsAsync(spreadsheetId, ct), tab);
        return await _reader.ReadTabAsync(spreadsheetId, gid, ct);
    }

    // 🔵 Intent: Null when the cell is outside the exported grid (it has no value).
    public async Task<string?> GetCellAsync(string spreadsheetId, string rangeA1, CancellationToken ct)
    {
        var range = ParseCell(rangeA1);
        var gid = GidOf(await _reader.GetTabsAsync(spreadsheetId, ct), range.Tab);
        return CellOf(await _reader.ReadTabAsync(spreadsheetId, gid, ct), range.Column, range.Row);
    }

    // 🔵 Intent: PRD F7 "never overwrite" + "verbatim text": the typer refuses a filled cell, text that Sheets would
    //    parse (formula, number, date) gets a leading apostrophe, and the write only counts once the CSV shows it.
    public async Task WriteEmptyCellAsync(string spreadsheetId, string rangeA1, string text, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(text);
        var range = ParseCell(rangeA1);

        var gid = GidOf(await _reader.GetTabsAsync(spreadsheetId, ct), range.Tab);
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        var cell = A1Notation.Cell(range.Column, range.Row);
        if (!await _typer.TypeIntoEmptyCellAsync(spreadsheetId, gid, cell, AsLiteral(normalized), ct))
        {
            throw new SheetAccessException(SheetErrorKind.Unknown, $"Cell {cell} was not empty in the browser; nothing was typed.");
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

        throw new SheetAccessException(SheetErrorKind.Unknown, $"Typed into {cell} but the public CSV does not show the text.");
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
        ?? throw new SheetAccessException(SheetErrorKind.NotFound, "Tab not found in the spreadsheet.");

    private static string? CellOf(IReadOnlyList<IReadOnlyList<string>> grid, int column, int row) =>
        row <= grid.Count && column <= grid[row - 1].Count ? grid[row - 1][column - 1] : null;

    // 🟡 Intent: Cells come from GoogleSheetWriter as 'Tab'!F12 (quotes doubled inside the tab name).
    private static SheetCell ParseCell(string rangeA1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rangeA1);
        var match = CellPattern().Match(rangeA1);
        return match.Success && A1Notation.TryParseCell(match.Groups["cell"].Value, out var column, out var row)
            ? new SheetCell(match.Groups["tab"].Value.Replace("''", "'", StringComparison.Ordinal), column, row)
            : throw new ArgumentException($"'{rangeA1}' is not a single cell.", nameof(rangeA1));
    }

    [GeneratedRegex(@"^'(?<tab>(?:[^']|'')*)'!(?<cell>[A-Za-z]{1,3}[1-9]\d*)$")]
    private static partial Regex CellPattern();

    [GeneratedRegex(@"^[\d\s.,/:%$¥€+-]+$")]
    private static partial Regex ValuePattern();

    private sealed record SheetCell(string Tab, int Column, int Row);
}
