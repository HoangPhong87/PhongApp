using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Validates the popup input (PRD F5, extended with the fixed row and the leave of the old app).</summary>
public static class ReportEntryValidator
{
    public const decimal MaxHours = 24m;

    private const string HoursRangeError = "Số giờ phải lớn hơn 0 và không quá 24";

    public static EntryValidationResult Validate(IReadOnlyList<EntryInput> rows) => Validate(new ReportInput(rows));

    // 🔵 Intent: A row counts once it has hours: then the ticket is required and 0 < hours ≤ 24. A row with a ticket but
    //    no hours is skipped silently (prefilled tickets not worked today). Duplicates compare the Excel task name, the
    //    fixed row included; only the later row is flagged. Total ≤ 24. Nothing to report → invalid, but no red text.
    public static EntryValidationResult Validate(ReportInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var entries = new List<ReportEntry>(input.Rows.Count + 1);
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        var total = 0m;

        var fixedLabel = (input.FixedLabel ?? "").Trim();
        var fixedHours = 0m;
        var fixedHoursError = fixedLabel.Length == 0 ? null : ValidateOptionalHours(input.FixedHoursText, allowZero: true, out fixedHours);
        if (fixedHoursError is null && fixedHours > 0)
        {
            entries.Add(new ReportEntry(fixedLabel, fixedHours, WorkAction.Task, IsFixed: true));
            seenKeys.Add(TicketNormalizer.ToMatchKey(fixedLabel));
            total += fixedHours;
        }

        var rowErrors = new List<RowError>(input.Rows.Count);
        for (var i = 0; i < input.Rows.Count; i++)
        {
            var row = input.Rows[i];
            var ticket = TicketNormalizer.ToOutput(row.Ticket ?? "");
            if (string.IsNullOrWhiteSpace(row.HoursText))
            {
                rowErrors.Add(new RowError(i, null, null));
                continue;
            }

            var hoursError = ValidateHours(row.HoursText, out var hours);
            var ticketError = ticket.Length == 0
                ? "Hãy nhập mã ticket"
                : seenKeys.Add(TicketNormalizer.ToMatchKey(WorkItemClassifier.ToExcelLabel(ticket))) ? null : "Mã ticket bị trùng";

            rowErrors.Add(new RowError(i, ticketError, hoursError));
            if (hoursError is null)
            {
                total += hours;
            }

            if (ticketError is null && hoursError is null)
            {
                entries.Add(new ReportEntry(ticket, hours, row.Action));
            }
        }

        var leaveHoursError = LeaveNoteFor(input, out var leaveNote);
        var formError = total > MaxHours ? "Tổng giờ vượt quá 24" : null;
        return new(rowErrors, formError, entries, leaveNote, fixedHoursError, leaveHoursError);
    }

    // 🔵 Intent: Hours only matter for 休み: empty = whole day (休み), otherwise 0 < hours ≤ 24 (N時間休み).
    private static string? LeaveNoteFor(ReportInput input, out string note)
    {
        note = "";
        if (input.Leave != LeaveKind.Hours)
        {
            note = LeaveNote.Build(input.Leave);
            return null;
        }

        var error = ValidateOptionalHours(input.LeaveHoursText, allowZero: false, out var hours);
        if (error is null)
        {
            note = LeaveNote.Build(LeaveKind.Hours, hours > 0 ? hours : null);
        }

        return error;
    }

    private static string? ValidateOptionalHours(string? text, bool allowZero, out decimal hours)
    {
        hours = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (!HoursParser.TryParse(text, out hours))
        {
            return "Số giờ không hợp lệ";
        }

        return hours > MaxHours || hours < 0 || (hours == 0 && !allowZero) ? HoursRangeError : null;
    }

    private static string? ValidateHours(string text, out decimal hours)
    {
        if (!HoursParser.TryParse(text, out hours))
        {
            return "Số giờ không hợp lệ";
        }

        return hours is <= 0 or > MaxHours ? HoursRangeError : null;
    }
}
