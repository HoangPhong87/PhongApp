using System.Text;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>RFC 4180 CSV parser for Google Sheets exports (quoted cells may contain commas, quotes and line breaks).</summary>
internal static class CsvTable
{
    // 🟡 Intent: Line breaks inside cells are normalized to "\n" so they compare equal to the typed report text.
    public static IReadOnlyList<IReadOnlyList<string>> Parse(string csv)
    {
        ArgumentNullException.ThrowIfNull(csv);
        var rows = new List<IReadOnlyList<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        var rowStarted = false;

        for (var i = 0; i < csv.Length; i++)
        {
            var c = csv[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < csv.Length && csv[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else if (c == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n')
                {
                    // CRLF inside a cell becomes LF (the LF is appended on the next iteration).
                }
                else
                {
                    cell.Append(c);
                }

                continue;
            }

            switch (c)
            {
                case '"':
                    quoted = true;
                    rowStarted = true;
                    break;
                case ',':
                    row.Add(cell.ToString());
                    cell.Clear();
                    rowStarted = true;
                    break;
                case '\r':
                    break;
                case '\n':
                    row.Add(cell.ToString());
                    rows.Add(row);
                    row = [];
                    cell.Clear();
                    rowStarted = false;
                    break;
                default:
                    cell.Append(c);
                    rowStarted = true;
                    break;
            }
        }

        if (rowStarted || cell.Length > 0)
        {
            row.Add(cell.ToString());
            rows.Add(row);
        }

        return rows;
    }
}
