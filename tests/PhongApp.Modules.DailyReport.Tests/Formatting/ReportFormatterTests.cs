using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Tests.Formatting;

public sealed class ReportFormatterTests
{
    private const string Indent = "　　　　";
    private static readonly DateOnly _dec03 = new(2026, 12, 3);

    private readonly ReportFormatter _formatter = new();

    [Fact]
    public void FormatSheetText_OneTicketDefaults_MatchesExpectedText()
    {
        var text = _formatter.FormatSheetText(Report(("#282511", 4m)), DailyReportSettings.DefaultTemplate, DailyReportSettings.DefaultTicketSentenceTemplate);

        Assert.Equal(
            $"・当日の実績:\n{Indent}#282511 を対応します。\n・課題 (課題がある場合だけ): 無し\n・翌日の外出予定 (外出する予定がある人): 無し",
            text);
    }

    [Fact]
    public void FormatSheetText_TwoTickets_EachLineGetsPrefix()
    {
        var text = _formatter.FormatSheetText(
            Report(("#282511", 4m), ("#282512", 4m)), DailyReportSettings.DefaultTemplate, DailyReportSettings.DefaultTicketSentenceTemplate);

        Assert.Contains($"・当日の実績:\n{Indent}#282511 を対応します。\n{Indent}#282512 を対応します。\n・課題", text, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatSheetText_CustomSentenceAndFullWidthHash_Applied()
    {
        var text = _formatter.FormatSheetText(Report(("＃282512", 1m)), "{tickets}", "{ticket} 対応済み");

        Assert.Equal("#282512 対応済み", text);
    }

    [Fact]
    public void FormatSheetText_PrefixAndSuffixOnTokenLine_AppliedPerTicket()
    {
        var text = _formatter.FormatSheetText(Report(("#1", 1m), ("#2", 1m)), "A\n- {tickets} ;\nB", "{ticket}");

        Assert.Equal("A\n- #1 ;\n- #2 ;\nB", text);
    }

    [Fact]
    public void FormatSheetText_OnlyFirstTokenReplaced()
    {
        var text = _formatter.FormatSheetText(Report(("#1", 1m)), "{tickets}\n{tickets}", "{ticket}");

        Assert.Equal("#1\n{tickets}", text);
    }

    [Fact]
    public void FormatSheetText_CrLfTemplate_OutputHasNoCarriageReturn()
    {
        var text = _formatter.FormatSheetText(Report(("#282511", 4m)), "・当日の実績:\r\n　{tickets}\r\n・課題: 無し", "{ticket} を対応します。\r\n");

        Assert.DoesNotContain('\r', text);
        Assert.Equal("・当日の実績:\n　#282511 を対応します。\n\n・課題: 無し", text);
    }

    [Fact]
    public void FormatSheetText_NoEntries_LeavesPrefixLine()
    {
        var text = _formatter.FormatSheetText(Report(), "A\n- {tickets}\nB", "{ticket}");

        Assert.Equal("A\n- \nB", text);
    }

    [Fact]
    public void FormatSheetText_TemplateWithoutTickets_Throws() =>
        Assert.Throws<ArgumentException>(() => _formatter.FormatSheetText(Report(("#1", 1m)), "no token", "{ticket}"));

    [Fact]
    public void FormatSheetText_SentenceWithoutTicket_Throws() =>
        Assert.Throws<ArgumentException>(() => _formatter.FormatSheetText(Report(("#1", 1m)), "{tickets}", "no token"));

    [Fact]
    public void FormatExcelSummary_TwoEntries_ListsHoursAndDay() =>
        Assert.Equal(
            "#282511 → 4:00, #282512 → 1:30 (ngày 03)",
            _formatter.FormatExcelSummary(Report(("#282511", 4m), ("＃282512", 1.5m))));

    [Fact]
    public void FormatClipboardText_AppendsHoursLines()
    {
        var report = Report(("#282511", 4m), ("#282512", 1.5m));

        Assert.Equal("SHEET\n\n#282511 — 4:00\n#282512 — 1:30", _formatter.FormatClipboardText(report, "SHEET"));
    }

    private static DailyReportData Report(params (string Ticket, decimal Hours)[] entries) =>
        new(_dec03, [.. entries.Select(e => new ReportEntry(e.Ticket, e.Hours))]);
}
