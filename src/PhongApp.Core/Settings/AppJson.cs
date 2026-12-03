using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace PhongApp.Core.Settings;

/// <summary>Shared System.Text.Json options for all PhongApp JSON files.</summary>
public static class AppJson
{
    // 🔵 Intent: camelCase + indented (task 002); relaxed escaping keeps Vietnamese/Japanese text readable in settings.json.
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };
        options.Converters.Add(new TimeOnlyHHmmJsonConverter());
        options.MakeReadOnly();
        return options;
    }
}
