using System.Text.RegularExpressions;

namespace PhongApp.Modules.DailyReport.Formatting;

/// <summary>Recognises ticket / bug / text / sentence items and writes them for the Sheet and the Excel task column.</summary>
public static partial class WorkItemClassifier
{
    public const string SentenceEnd = "。";

    // 🔵 Intent: Order of the old DailyReport app: sentence (Sheet only) → bug + number → ticket number → text.
    //    The value is the part templates insert: no '#', no "bug" prefix, no description after the number.
    public static (WorkKind Kind, string Value) Classify(string label, bool allowSentence = true)
    {
        ArgumentNullException.ThrowIfNull(label);
        var text = label.Trim();

        if (allowSentence && text.EndsWith(SentenceEnd, StringComparison.Ordinal))
        {
            return (WorkKind.Sentence, text);
        }

        var bug = BugPrefix().Match(text);
        if (bug.Success)
        {
            var number = TicketNumber().Match(bug.Groups[1].Value.Trim());
            return number.Success ? (WorkKind.Bug, number.Groups[1].Value) : (WorkKind.Text, text);
        }

        var ticket = TicketNumber().Match(text);
        if (ticket.Success)
        {
            return (WorkKind.Ticket, ticket.Groups[1].Value);
        }

        // A description is only cut after an explicit '#', so "8 gio hop" is not ticket 8.
        var head = TicketHead().Match(text);
        return head.Success ? (WorkKind.Ticket, head.Groups[1].Value) : (WorkKind.Text, text);
    }

    // 🔵 Intent: Several items in one box are split on , ， 、 — but only when that really yields a ticket or bug,
    //    so Japanese text such as "会議、レビュー" stays whole. A sentence is never split.
    public static IReadOnlyList<string> SplitParts(string label, bool allowSentence = true)
    {
        ArgumentNullException.ThrowIfNull(label);
        var text = label.Trim();
        if (text.Length == 0)
        {
            return [];
        }

        if (allowSentence && text.EndsWith(SentenceEnd, StringComparison.Ordinal))
        {
            return [text];
        }

        var parts = WorkSplit().Split(text).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        if (parts.Count < 2)
        {
            return [text];
        }

        return parts.Any(p => Classify(p, allowSentence: false).Kind is WorkKind.Ticket or WorkKind.Bug) ? parts : [text];
    }

    // 🔵 Intent: Sheet form of one typed box: each part through the format of its kind ({value} placeholder).
    public static string ToSheetLabel(string label, string ticketFormat, string bugFormat, string separator)
    {
        ArgumentNullException.ThrowIfNull(ticketFormat);
        ArgumentNullException.ThrowIfNull(bugFormat);
        return string.Join(separator, SplitParts(label).Select(part =>
        {
            var (kind, value) = Classify(part);
            return kind switch
            {
                WorkKind.Ticket => ticketFormat.Replace("{value}", value, StringComparison.Ordinal),
                WorkKind.Bug => bugFormat.Replace("{value}", value, StringComparison.Ordinal),
                _ => value,
            };
        }));
    }

    // 🔵 Intent: Excel task column = the row-matching key, so one ticket always gives the same text: "#number"
    //    (description cut, even inside a sentence); bug and text are kept as typed.
    public static string ToExcelLabel(string label, string separator = ", ")
    {
        ArgumentNullException.ThrowIfNull(label);
        return string.Join(separator, SplitParts(label, allowSentence: false).Select(part =>
        {
            var (kind, value) = Classify(part, allowSentence: false);
            return kind == WorkKind.Ticket ? "#" + value : part;
        }));
    }

    [GeneratedRegex(@"^(?:bug|バグ|バーグ)\s*[:\-#＃]?\s*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex BugPrefix();

    [GeneratedRegex(@"^[#＃]?\s*(\d+)$")]
    private static partial Regex TicketNumber();

    [GeneratedRegex(@"^[#＃]\s*(\d+)")]
    private static partial Regex TicketHead();

    [GeneratedRegex("[,，、]")]
    private static partial Regex WorkSplit();
}
