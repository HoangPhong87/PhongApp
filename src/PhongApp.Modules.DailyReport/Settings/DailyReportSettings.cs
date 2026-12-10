namespace PhongApp.Modules.DailyReport.Settings;

/// <summary>The "dailyReport" section of settings.json. Defaults contain no personal values.</summary>
public sealed record DailyReportSettings
{
    public const string SectionKey = "dailyReport";

    public const string DefaultTemplate =
        "・当日の実績:\n　　　　{tickets}\n・課題 (課題がある場合だけ): 無し\n・翌日の外出予定 (外出する予定がある人): 無し";

    public const string DefaultTicketSentenceTemplate = "{ticket} を対応します。";

    public const string DefaultResearchSentenceTemplate = "{ticket} を調査します。";

    /// <summary>Edited in the general "Cài đặt" tab through IReportTimeSetting.</summary>
    public TimeOnly ReminderTime { get; init; } = new(17, 30);

    public SheetSettings Sheet { get; init; } = new();

    /// <summary>Report text template; must contain {tickets}.</summary>
    public string Template { get; init; } = DefaultTemplate;

    /// <summary>Line for the Task items (name kept for settings.json compatibility); {ticket} = the joined items.</summary>
    public string TicketSentenceTemplate { get; init; } = DefaultTicketSentenceTemplate;

    /// <summary>Line for the 調査 items; {ticket} = the joined items.</summary>
    public string ResearchSentenceTemplate { get; init; } = DefaultResearchSentenceTemplate;

    /// <summary>How a ticket number is written on the Sheet; {value} = the number.</summary>
    public string TicketFormat { get; init; } = "＃{value}";

    /// <summary>How a bug number is written on the Sheet; {value} = the number.</summary>
    public string BugFormat { get; init; } = "バーグ＃{value}";

    /// <summary>Label of the fixed first work row (hours only, written verbatim); empty = no fixed row.</summary>
    public string FixedTaskLabel { get; init; } = "";

    public ExcelSettings Excel { get; init; } = new();
}
