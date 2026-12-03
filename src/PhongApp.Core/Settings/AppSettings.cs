using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhongApp.Core.Settings;

/// <summary>Root of settings.json. Module sections (e.g. "dailyReport") are kept as raw JSON so Core never references module types.</summary>
public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public GeneralSettings General { get; init; } = new();

    /// <summary>Unknown top-level properties = module sections, preserved as-is on save.</summary>
    [JsonExtensionData]
#pragma warning disable CA2227 // System.Text.Json extension data needs a settable dictionary.
    public Dictionary<string, JsonElement> Sections { get; init; } = [];
#pragma warning restore CA2227
}
