namespace PhongApp.Core.Settings;

/// <summary>Runtime state persisted in state.json (not user settings).</summary>
public sealed record AppState
{
    /// <summary>Day the reminder popup was last shown (or the report was successfully submitted) — prevents a second popup that day.</summary>
    public DateOnly? LastReminderShownDate { get; init; }
}
