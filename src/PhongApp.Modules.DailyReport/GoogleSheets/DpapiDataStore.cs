using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Google.Apis.Json;
using Google.Apis.Util.Store;
using PhongApp.Core.Platform;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>
/// Google <see cref="IDataStore"/> kept in one DPAPI-encrypted file (a JSON dictionary of serialized values),
/// so the OAuth refresh token never touches the disk in plain text.
/// </summary>
public sealed class DpapiDataStore(string filePath, ISecretProtector protector) : IDataStore
{
    private readonly Lock _lock = new();

    // 🔵 Intent: Same key scheme as Google's FileDataStore (type + key); values serialized with Google's serializer.
    //    The lock serializes the read-modify-write, since the token is also refreshed from background threads.
    public Task StoreAsync<T>(string key, T value)
    {
        var fullKey = FullKey<T>(key);
        lock (_lock)
        {
            var entries = Load();
            entries[fullKey] = NewtonsoftJsonSerializer.Instance.Serialize(value);
            Save(entries);
        }

        return Task.CompletedTask;
    }

    // 🔵 Intent: Removes one key and keeps the others.
    public Task DeleteAsync<T>(string key)
    {
        var fullKey = FullKey<T>(key);
        lock (_lock)
        {
            var entries = Load();
            if (entries.Remove(fullKey))
            {
                Save(entries);
            }
        }

        return Task.CompletedTask;
    }

    // 🔵 Intent: Missing key → default (null for TokenResponse), as Google's stores do.
    public Task<T> GetAsync<T>(string key) => Task.FromResult(Get<T>(key));

    // 🔵 Intent: Sign-out — the whole file goes away.
    public Task ClearAsync()
    {
        lock (_lock)
        {
            File.Delete(filePath);
        }

        return Task.CompletedTask;
    }

    /// <summary>Synchronous read, used by the auth service for its cached status.</summary>
    internal T Get<T>(string key)
    {
        var fullKey = FullKey<T>(key);
        lock (_lock)
        {
            return Load().TryGetValue(fullKey, out var json) ? NewtonsoftJsonSerializer.Instance.Deserialize<T>(json) : default!;
        }
    }

    private static string FullKey<T>(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return $"{typeof(T).FullName}-{key}";
    }

    // 🟡 Intent: A missing, foreign (other Windows user) or corrupt file reads as empty: the user signs in again
    //    and the next store overwrites it.
    private Dictionary<string, string> Load()
    {
        if (!File.Exists(filePath))
        {
            return [];
        }

        try
        {
            var plain = protector.Unprotect(File.ReadAllBytes(filePath));
            return JsonSerializer.Deserialize<Dictionary<string, string>>(plain) ?? [];
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            return [];
        }
    }

    // 🟡 Intent: Write a temp file and move it over the old one, so a crash never leaves a truncated token file.
    private void Save(Dictionary<string, string> entries)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
        var temp = $"{filePath}.{Guid.NewGuid():N}.tmp";
        File.WriteAllBytes(temp, protector.Protect(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(entries))));
        File.Move(temp, filePath, overwrite: true);
    }
}
