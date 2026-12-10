using System.Globalization;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Formatting;

/// <summary>Default <see cref="IReportFormatter"/>; output always uses "\n" line breaks.</summary>
public sealed class ReportFormatter : IReportFormatter
{
    private const string TicketsToken = "{tickets}";
    private const string TicketToken = "{ticket}";
    private const string Separator = ", ";

    // 🔵 Intent: Old DailyReport layout: fixed row (verbatim, Task verb) → all Task items on one line → all 調査 items
    //    on one line → each "。" sentence on its own line without a verb. The text around the first {tickets} on its
    //    line is a per-line prefix/suffix. No work line at all → "" so the caller skips the Sheet.
    public string FormatSheetText(DailyReportData report, DailyReportSettings settings)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(settings);
        var template = NormalizeNewLines(settings.Template ?? "");
        var taskSentence = NormalizeNewLines(settings.TicketSentenceTemplate ?? "");
        var researchSentence = NormalizeNewLines(settings.ResearchSentenceTemplate ?? "");

        var tokenIndex = template.IndexOf(TicketsToken, StringComparison.Ordinal);
        if (tokenIndex < 0)
        {
            throw new ArgumentException($"Template must contain {TicketsToken}.", nameof(settings));
        }

        if (!taskSentence.Contains(TicketToken, StringComparison.Ordinal)
            || !researchSentence.Contains(TicketToken, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Sentence templates must contain {TicketToken}.", nameof(settings));
        }

        var lines = WorkLines(report, settings, taskSentence, researchSentence);
        if (lines.Count == 0)
        {
            return "";
        }

        var afterToken = tokenIndex + TicketsToken.Length;
        var lineStart = tokenIndex == 0 ? 0 : template.LastIndexOf('\n', tokenIndex - 1) + 1;
        var lineEnd = template.IndexOf('\n', afterToken);
        if (lineEnd < 0)
        {
            lineEnd = template.Length;
        }

        var prefix = template[lineStart..tokenIndex];
        var suffix = template[afterToken..lineEnd];
        return template[..lineStart] + string.Join('\n', lines.Select(l => prefix + l + suffix)) + template[lineEnd..];
    }

    // 🔵 Intent: Clipboard fallback = Sheet text + blank line + "task — h:mm" lines + the leave note.
    public string FormatClipboardText(DailyReportData report, string sheetText)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(sheetText);
        var lines = report.Entries.Select(e => $"{ExcelLabel(e)} — {HoursText.ToHmm(e.Hours)}").ToList();
        if (report.LeaveNote.Length > 0)
        {
            lines.Add($"Note: {report.LeaveNote}");
        }

        if (lines.Count == 0)
        {
            return sheetText;
        }

        var tail = string.Join('\n', lines);
        return sheetText.Length == 0 ? tail : sheetText + "\n\n" + tail;
    }

    // 🔵 Intent: Short result line for the Excel target, with the Excel task names and the leave note; day as two digits.
    public string FormatExcelSummary(DailyReportData report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var parts = report.Entries.Select(e => $"{ExcelLabel(e)} → {HoursText.ToHmm(e.Hours)}").ToList();
        if (report.LeaveNote.Length > 0)
        {
            parts.Add($"Note: {report.LeaveNote}");
        }

        return string.Join(", ", parts) + string.Create(CultureInfo.InvariantCulture, $" (ngày {report.Date.Day:00})");
    }

    /// <summary>Text of the Excel task column for an entry: the fixed row verbatim, other rows canonical (#number).</summary>
    public static string ExcelLabel(ReportEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsFixed ? entry.Ticket.Trim() : WorkItemClassifier.ToExcelLabel(entry.Ticket);
    }

    private static List<string> WorkLines(DailyReportData report, DailyReportSettings settings, string taskSentence, string researchSentence)
    {
        var lines = new List<string>();
        var worked = report.Entries.Where(e => e.Hours > 0).ToList();

        foreach (var fixedEntry in worked.Where(e => e.IsFixed))
        {
            var label = fixedEntry.Ticket.Trim();
            lines.Add(IsSentence(label) ? label : Sentence(taskSentence, label));
        }

        var items = worked.Where(e => !e.IsFixed && !IsSentence(e.Ticket)).ToList();
        foreach (var (action, sentence) in new[] { (WorkAction.Task, taskSentence), (WorkAction.Research, researchSentence) })
        {
            var labels = items
                .Where(e => e.Action == action)
                .Select(e => WorkItemClassifier.ToSheetLabel(e.Ticket, settings.TicketFormat ?? "", settings.BugFormat ?? "", Separator))
                .ToList();
            if (labels.Count > 0)
            {
                lines.Add(Sentence(sentence, string.Join(Separator, labels)));
            }
        }

        lines.AddRange(worked.Where(e => !e.IsFixed && IsSentence(e.Ticket)).Select(e => e.Ticket.Trim()));
        return lines;
    }

    private static bool IsSentence(string label) => WorkItemClassifier.Classify(label).Kind == WorkKind.Sentence;

    private static string Sentence(string template, string work) => template.Replace(TicketToken, work, StringComparison.Ordinal);

    private static string NormalizeNewLines(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
}
