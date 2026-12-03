using System.Globalization;
using System.Text.RegularExpressions;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>A1 notation helpers shared by the Google Sheet and Excel code (column letters, cells, tab quoting).</summary>
public static partial class A1Notation
{
    /// <summary>Last Excel column (XFD); Google Sheets allows fewer, so this is a safe upper bound.</summary>
    public const int MaxColumn = 16384;

    private const int MaxRow = 1_048_576;

    // 🔵 Intent: §5.2 — 1-based column index to letters (1 → A, 27 → AA, 703 → AAA).
    public static string ColumnLetter(int oneBasedIndex)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(oneBasedIndex, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(oneBasedIndex, MaxColumn);
        Span<char> buffer = stackalloc char[3];
        var position = buffer.Length;
        for (var n = oneBasedIndex; n > 0; n = (n - 1) / 26)
        {
            buffer[--position] = (char)('A' + ((n - 1) % 26));
        }

        return new string(buffer[position..]);
    }

    // 🔵 Intent: Letters to 1-based index; throws for anything that is not 1–3 letters within XFD.
    public static int ColumnIndex(string letters) =>
        TryColumnIndex(letters, out var index)
            ? index
            : throw new ArgumentException($"Invalid column letters '{letters}'.", nameof(letters));

    // 🟡 Intent: Non-throwing variant for settings validation (case-insensitive).
    public static bool TryColumnIndex(string? letters, out int index)
    {
        index = 0;
        if (string.IsNullOrEmpty(letters) || letters.Length > 3)
        {
            return false;
        }

        foreach (var c in letters)
        {
            var upper = char.ToUpperInvariant(c);
            if (upper is < 'A' or > 'Z')
            {
                index = 0;
                return false;
            }

            index = (index * 26) + (upper - 'A' + 1);
        }

        if (index > MaxColumn)
        {
            index = 0;
            return false;
        }

        return true;
    }

    // 🔵 Intent: Tab names are always quoted; embedded quotes are doubled ('It''s').
    public static string QuoteTab(string tabName)
    {
        ArgumentNullException.ThrowIfNull(tabName);
        return $"'{tabName.Replace("'", "''", StringComparison.Ordinal)}'";
    }

    // 🔵 Intent: (5, 3) → "E3".
    public static string Cell(int column, int row)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(row, 1);
        return ColumnLetter(column) + row.ToString(CultureInfo.InvariantCulture);
    }

    // 🟡 Intent: Parses a single-cell address such as "A3" (used for the Excel year/month cells).
    public static bool TryParseCell(string? cell, out int column, out int row)
    {
        column = 0;
        row = 0;
        var match = CellPattern().Match(cell ?? string.Empty);
        if (!match.Success
            || !TryColumnIndex(match.Groups[1].Value, out var c)
            || !int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var r)
            || r > MaxRow)
        {
            return false;
        }

        (column, row) = (c, r);
        return true;
    }

    [GeneratedRegex("^([A-Za-z]{1,3})([1-9][0-9]{0,6})$")]
    private static partial Regex CellPattern();
}
