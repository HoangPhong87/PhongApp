using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhongApp.Core.Settings;

/// <summary>Serializes <see cref="TimeOnly"/> as "HH:mm" (e.g. "17:30").</summary>
public sealed class TimeOnlyHHmmJsonConverter : JsonConverter<TimeOnly>
{
    private const string Format = "HH:mm";

    // 🔵 Intent: Strict "HH:mm" parsing — "25:00", "8:5" or seconds are rejected so bad settings surface as load errors.
    public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"Expected a time string in \"{Format}\" format.");
        }

        var text = reader.GetString();
        return TimeOnly.TryParseExact(text, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
            ? value
            : throw new JsonException($"Invalid time \"{text}\"; expected \"{Format}\".");
    }

    // 🔵 Intent: Always two-digit hour and minute.
    public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.ToString(Format, CultureInfo.InvariantCulture));
    }
}
