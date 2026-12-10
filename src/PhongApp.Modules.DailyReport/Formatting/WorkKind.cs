namespace PhongApp.Modules.DailyReport.Formatting;

/// <summary>What a typed work item is, recognised from the text itself.</summary>
public enum WorkKind
{
    /// <summary>A ticket number, with or without '#' and a trailing description.</summary>
    Ticket,

    /// <summary>"bug" / バグ / バーグ followed by a number.</summary>
    Bug,

    /// <summary>Anything else, kept as typed.</summary>
    Text,

    /// <summary>A full sentence ending with "。": kept verbatim, no verb is added.</summary>
    Sentence,
}
