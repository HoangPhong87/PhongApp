namespace PhongApp.Modules.DailyReport.Settings;

/// <summary>The "dailyReport" section of settings.json. Defaults contain no personal values.</summary>
public sealed record DailyReportSettings
{
    public const string SectionKey = "dailyReport";

    public const string DefaultTemplate =
        "・当日の実績:\n　　　　{tickets}\n・課題 (課題がある場合だけ): 無し\n・翌日の外出予定 (外出する予定がある人): 無し";

    public const string DefaultTicketSentenceTemplate = "{ticket} を対応します。";

    /// <summary>Edited in the general "Cài đặt" tab through IReportTimeSetting.</summary>
    public TimeOnly ReminderTime { get; init; } = new(17, 30);

    public SheetSettings Sheet { get; init; } = new();

    /// <summary>Report text template; must contain {tickets}.</summary>
    public string Template { get; init; } = DefaultTemplate;

    /// <summary>Sentence per ticket; must contain {ticket}.</summary>
    public string TicketSentenceTemplate { get; init; } = DefaultTicketSentenceTemplate;

    public ExcelSettings Excel { get; init; } = new();
}
