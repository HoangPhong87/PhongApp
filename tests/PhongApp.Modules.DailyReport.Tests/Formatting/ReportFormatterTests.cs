using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;

namespace PhongApp.Modules.DailyReport.Tests.Formatting;

public sealed class ReportFormatterTests
{
    private const string Indent = "　　　　";
    private const string Tail = "\n・課題 (課題がある場合だけ): 無し\n・翌日の外出予定 (外出する予定がある人): 無し";
    private static readonly DateOnly _dec03 = new(2026, 12, 3);
    private static readonly DailyReportSettings _defaults = new();

    private readonly ReportFormatter _formatter = new();

    [Fact]
    public void FormatSheetText_OneTicketDefaults_MatchesExpectedText()
    {
        var text = _formatter.FormatSheetText(Report(Entry("#282511", 4m)), _defaults);

        Assert.Equal($"・当日の実績:\n{Indent}＃282511 を対応します。{Tail}", text);
    }

    [Fact]
    public void FormatSheetText_AllKinds_GroupedLikeOldApp()
    {
        var report = Report(
            new ReportEntry("Refactor + free test", 2m, IsFixed: true),
            Entry("111222", 2m),
            Entry("bug 333444", 1m),
            Entry("#555666 sua man hinh", 1m, WorkAction.Research),
            Entry("本社の研修に参加します。", 1m, WorkAction.Research),
            Entry("会議、レビュー", 1m));

        var text = _formatter.FormatSheetText(report, _defaults);

        Assert.Equal(
            "・当日の実績:\n"
            + $"{Indent}Refactor + free test を対応します。\n"
            + $"{Indent}＃111222, バーグ＃333444, 会議、レビュー を対応します。\n"
            + $"{Indent}＃555666 を調査します。\n"
            + $"{Indent}本社の研修に参加します。"
            + Tail,
            text);
    }

    [Fact]
    public void FormatSheetText_CommaSeparatedTickets_SplitAndFormatted()
    {
        var text = _formatter.FormatSheetText(Report(Entry("#277899, 277900，277891", 3m)), _defaults with { Template = "{tickets}" });

        Assert.Equal("＃277899, ＃277900, ＃277891 を対応します。", text);
    }

    [Fact]
    public void FormatSheetText_FixedRowVerbatim_NotClassified()
    {
        var text = _formatter.FormatSheetText(Report(new ReportEntry("#1 review", 1m, IsFixed: true)), _defaults with { Template = "{tickets}" });

        Assert.Equal("#1 review を対応します。", text);
    }

    [Fact]
    public void FormatSheetText_OnlyResearch_NoTaskLine()
    {
        var text = _formatter.FormatSheetText(Report(Entry("1", 1m, WorkAction.Research)), _defaults with { Template = "{tickets}" });

        Assert.Equal("＃1 を調査します。", text);
    }

    [Fact]
    public void FormatSheetText_CustomFormatsAndSentences_Applied()
    {
        var settings = _defaults with
        {
            Template = "{tickets}",
            TicketSentenceTemplate = "{ticket} 対応済み",
            ResearchSentenceTemplate = "調査: {ticket}",
            TicketFormat = "#{value}",
            BugFormat = "Bug {value}",
        };

        var text = _formatter.FormatSheetText(Report(Entry("＃1", 1m), Entry("bug 2", 1m), Entry("3", 1m, WorkAction.Research)), settings);

        Assert.Equal("#1, Bug 2 対応済み\n調査: #3", text);
    }

    [Fact]
    public void FormatSheetText_PrefixAndSuffixOnTokenLine_AppliedPerLine()
    {
        var text = _formatter.FormatSheetText(
            Report(Entry("1", 1m), Entry("2", 1m, WorkAction.Research)),
            _defaults with { Template = "A\n- {tickets} ;\nB", TicketSentenceTemplate = "{ticket}", ResearchSentenceTemplate = "R {ticket}" });

        Assert.Equal("A\n- ＃1 ;\n- R ＃2 ;\nB", text);
    }

    [Fact]
    public void FormatSheetText_OnlyFirstTokenReplaced()
    {
        var text = _formatter.FormatSheetText(Report(Entry("1", 1m)), _defaults with { Template = "{tickets}\n{tickets}", TicketSentenceTemplate = "{ticket}" });

        Assert.Equal("＃1\n{tickets}", text);
    }

    [Fact]
    public void FormatSheetText_CrLfTemplate_OutputHasNoCarriageReturn()
    {
        var text = _formatter.FormatSheetText(
            Report(Entry("#282511", 4m)),
            _defaults with { Template = "・当日の実績:\r\n　{tickets}\r\n・課題: 無し", TicketSentenceTemplate = "{ticket} を対応します。\r\n" });

        Assert.DoesNotContain('\r', text);
        Assert.Equal("・当日の実績:\n　＃282511 を対応します。\n\n・課題: 無し", text);
    }

    [Fact]
    public void FormatSheetText_NoEntries_ReturnsEmpty() =>
        Assert.Equal("", _formatter.FormatSheetText(Report() with { LeaveNote = "休み" }, _defaults));

    [Fact]
    public void FormatSheetText_TemplateWithoutTickets_Throws() =>
        Assert.Throws<ArgumentException>(() => _formatter.FormatSheetText(Report(Entry("1", 1m)), _defaults with { Template = "no token" }));

    [Theory]
    [InlineData("TicketSentenceTemplate")]
    [InlineData("ResearchSentenceTemplate")]
    public void FormatSheetText_SentenceWithoutTicket_Throws(string field)
    {
        var settings = field == "TicketSentenceTemplate"
            ? _defaults with { TicketSentenceTemplate = "no token" }
            : _defaults with { ResearchSentenceTemplate = "no token" };

        Assert.Throws<ArgumentException>(() => _formatter.FormatSheetText(Report(Entry("1", 1m)), settings));
    }

    [Fact]
    public void FormatExcelSummary_Entries_UsesExcelLabels() =>
        Assert.Equal(
            "Refactor → 1:00, #282511 → 4:00, #282512 → 1:30 (ngày 03)",
            _formatter.FormatExcelSummary(Report(
                new ReportEntry("Refactor", 1m, IsFixed: true), Entry("#282511 mo ta", 4m), Entry("＃282512", 1.5m))));

    [Fact]
    public void FormatExcelSummary_WithLeave_AddsNote() =>
        Assert.Equal(
            "#1 → 4:00, Note: AM休 (ngày 03)",
            _formatter.FormatExcelSummary(Report(Entry("1", 4m)) with { LeaveNote = "AM休" }));

    [Fact]
    public void FormatExcelSummary_LeaveOnly_OnlyNote() =>
        Assert.Equal("Note: 休み (ngày 03)", _formatter.FormatExcelSummary(Report() with { LeaveNote = "休み" }));

    [Fact]
    public void FormatClipboardText_AppendsHoursLines()
    {
        var report = Report(Entry("#282511", 4m), Entry("282512", 1.5m)) with { LeaveNote = "PM休" };

        Assert.Equal("SHEET\n\n#282511 — 4:00\n#282512 — 1:30\nNote: PM休", _formatter.FormatClipboardText(report, "SHEET"));
    }

    [Fact]
    public void FormatClipboardText_NoSheetText_OnlyLines() =>
        Assert.Equal("Note: 休み", _formatter.FormatClipboardText(Report() with { LeaveNote = "休み" }, ""));

    private static ReportEntry Entry(string ticket, decimal hours, WorkAction action = WorkAction.Task) => new(ticket, hours, action);

    private static DailyReportData Report(params ReportEntry[] entries) => new(_dec03, entries);
}
