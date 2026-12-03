using System.IO;
using System.Text.Json;

namespace PhongApp.Core.Settings;

/// <summary>Shared JSON file helper for the settings and state stores.</summary>
internal static class JsonFile
{
    internal readonly record struct ReadResult<T>(T? Value, Exception? Error, string? QuarantinedPath);

    // 🔵 Intent: Missing file → (null, no error). Unreadable/corrupt file → renamed to "*.corrupt-{id}" so the
    //    next save does not overwrite the evidence, and the caller falls back to defaults (task 002).
    public static ReadResult<T> Read<T>(string path)
    {
        if (!File.Exists(path))
        {
            return new(default, null, null);
        }

        try
        {
            var json = File.ReadAllText(path);
            return new(JsonSerializer.Deserialize<T>(json, AppJson.Options), null, null);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            return new(default, ex, TryQuarantine(path));
        }
    }

    // 🔵 Intent: Atomic replace — write "<file>.tmp" next to the target, then File.Move(overwrite: true).
    public static void Write<T>(string path, T value)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(value, AppJson.Options));
        File.Move(tempPath, path, overwrite: true);
    }

    private static string? TryQuarantine(string path)
    {
        var target = $"{path}.corrupt-{Guid.NewGuid():N}";
        try
        {
            File.Move(path, target);
            return target;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
