using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Validates the popup rows (PRD F5).</summary>
public static class ReportEntryValidator
{
    public const decimal MaxHours = 24m;

    // 🔵 Intent: F5 rules: at least one row, ticket required, 0 < hours ≤ 24, total ≤ 24, no duplicate ticket
    //    (compared by match key; only the later row is flagged). Tickets are stored in output form.
    public static EntryValidationResult Validate(IReadOnlyList<EntryInput> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0)
        {
            return new([], "Cần ít nhất 1 dòng", []);
        }

        var rowErrors = new List<RowError>(rows.Count);
        var entries = new List<ReportEntry>(rows.Count);
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        var total = 0m;

        for (var i = 0; i < rows.Count; i++)
        {
            var ticket = TicketNormalizer.ToOutput(rows[i].Ticket ?? "");
            var ticketError = ValidateTicket(ticket, seenKeys);
            var hoursError = ValidateHours(rows[i].HoursText, out var hours);

            rowErrors.Add(new RowError(i, ticketError, hoursError));
            if (hoursError is null)
            {
                total += hours;
            }

            if (ticketError is null && hoursError is null)
            {
                entries.Add(new ReportEntry(ticket, hours));
            }
        }

        var formError = total > MaxHours ? "Tổng giờ vượt quá 24" : null;
        return new(rowErrors, formError, entries);
    }

    private static string? ValidateTicket(string ticket, HashSet<string> seenKeys)
    {
        if (ticket.Length == 0)
        {
            return "Hãy nhập mã ticket";
        }

        return seenKeys.Add(TicketNormalizer.ToMatchKey(ticket)) ? null : "Mã ticket bị trùng";
    }

    private static string? ValidateHours(string? text, out decimal hours)
    {
        hours = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return "Hãy nhập số giờ";
        }

        if (!HoursParser.TryParse(text, out hours))
        {
            return "Số giờ không hợp lệ";
        }

        return hours is <= 0 or > MaxHours ? "Số giờ phải lớn hơn 0 và không quá 24" : null;
    }
}
