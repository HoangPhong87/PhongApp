namespace PhongApp.Core.Settings;

/// <summary>"general" section of settings.json (tab Cài đặt).</summary>
public sealed record GeneralSettings
{
    public bool StartWithWindows { get; init; }

    /// <summary>User-entered days off; serialized as "yyyy-MM-dd".</summary>
    public IReadOnlyList<DateOnly> Holidays { get; init; } = [];
}
