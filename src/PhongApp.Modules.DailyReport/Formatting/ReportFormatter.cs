using System.Globalization;
using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.Formatting;

/// <summary>Default <see cref="IReportFormatter"/>; output always uses "\n" line breaks.</summary>
public sealed class ReportFormatter : IReportFormatter
{
    private const string TicketsToken = "{tickets}";
    private const string TicketToken = "{ticket}";

    // 🔵 Intent: The text around the first {tickets} on its line is a per-ticket prefix/suffix, so every ticket line
    //    gets the same indent (task 010). 🟡 With no entries the line keeps only prefix + suffix.
    public string FormatSheetText(DailyReportData report, string reportTemplate, string sentenceTemplate)
    {
        ArgumentNullException.ThrowIfNull(report);
        reportTemplate = NormalizeNewLines(reportTemplate ?? throw new ArgumentNullException(nameof(reportTemplate)));
        sentenceTemplate = NormalizeNewLines(sentenceTemplate ?? throw new ArgumentNullException(nameof(sentenceTemplate)));

        var tokenIndex = reportTemplate.IndexOf(TicketsToken, StringComparison.Ordinal);
        if (tokenIndex < 0)
        {
            throw new ArgumentException($"Template must contain {TicketsToken}.", nameof(reportTemplate));
        }

        if (!sentenceTemplate.Contains(TicketToken, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Sentence template must contain {TicketToken}.", nameof(sentenceTemplate));
        }

        var afterToken = tokenIndex + TicketsToken.Length;
        var lineStart = tokenIndex == 0 ? 0 : reportTemplate.LastIndexOf('\n', tokenIndex - 1) + 1;
        var lineEnd = reportTemplate.IndexOf('\n', afterToken);
        if (lineEnd < 0)
        {
            lineEnd = reportTemplate.Length;
        }

        var prefix = reportTemplate[lineStart..tokenIndex];
        var suffix = reportTemplate[afterToken..lineEnd];
        var lines = report.Entries.Count == 0
            ? [prefix + suffix]
            : report.Entries.Select(e =>
                prefix + sentenceTemplate.Replace(TicketToken, TicketNormalizer.ToOutput(e.Ticket), StringComparison.Ordinal) + suffix);

        return reportTemplate[..lineStart] + string.Join('\n', lines) + reportTemplate[lineEnd..];
    }

    // 🔵 Intent: Clipboard fallback = Sheet text + blank line + "ticket — h:mm" lines (task 010).
    public string FormatClipboardText(DailyReportData report, string sheetText)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(sheetText);
        if (report.Entries.Count == 0)
        {
            return sheetText;
        }

        var hoursLines = report.Entries.Select(e => $"{TicketNormalizer.ToOutput(e.Ticket)} — {HoursText.ToHmm(e.Hours)}");
        return sheetText + "\n\n" + string.Join('\n', hoursLines);
    }

    // 🔵 Intent: Short result line for the Excel target (task 010), day as two digits.
    public string FormatExcelSummary(DailyReportData report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var parts = report.Entries.Select(e => $"{TicketNormalizer.ToOutput(e.Ticket)} → {HoursText.ToHmm(e.Hours)}");
        return string.Join(", ", parts) + string.Create(CultureInfo.InvariantCulture, $" (ngày {report.Date.Day:00})");
    }

    private static string NormalizeNewLines(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
}
