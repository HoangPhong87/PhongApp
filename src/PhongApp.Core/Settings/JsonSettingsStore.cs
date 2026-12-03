using System.IO;
using System.Text.Json;

namespace PhongApp.Core.Settings;

public sealed class JsonSettingsStore : ISettingsStore
{
    private readonly IAppPaths _paths;
    private readonly Lock _gate = new();
    private AppSettings _current;

    // 🔵 Intent: Load once at construction; a corrupt file falls back to defaults with a message instead of crashing (task 002).
    public JsonSettingsStore(IAppPaths paths)
    {
        _paths = paths;
        var result = JsonFile.Read<AppSettings>(paths.SettingsFile);
        _current = Normalize(result.Value ?? new AppSettings());
        if (result.Error is not null)
        {
            LoadError = $"Không đọc được file cài đặt settings.json (đã chuyển sang {Path.GetFileName(result.QuarantinedPath)}). App dùng cài đặt mặc định.";
        }
    }

    public event EventHandler<AppSettings>? Changed;

    public AppSettings Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public string? LoadError { get; }

    // 🔵 Intent: Atomic write (temp file + move) so a crash mid-save never leaves a half-written settings.json.
    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var normalized = Normalize(settings);
        lock (_gate)
        {
            JsonFile.Write(_paths.SettingsFile, normalized);
            _current = normalized;
        }

        Changed?.Invoke(this, normalized);
    }

    // 🟡 Intent: Modules own their section types; Core only stores the raw JSON element under the key.
    public T GetSection<T>(string key)
        where T : class, new()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return Current.Sections.TryGetValue(key, out var element)
            ? element.Deserialize<T>(AppJson.Options) ?? new T()
            : new T();
    }

    // 🟡 Intent: Copy the section map so the previous AppSettings instance (possibly held by listeners) is never mutated.
    public void SaveSection<T>(string key, T section)
        where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(section);
        AppSettings updated;
        lock (_gate)
        {
            var sections = new Dictionary<string, JsonElement>(_current.Sections)
            {
                [key] = JsonSerializer.SerializeToElement(section, AppJson.Options),
            };
            updated = _current with { Sections = sections };
            JsonFile.Write(_paths.SettingsFile, updated);
            _current = updated;
        }

        Changed?.Invoke(this, updated);
    }

    // 🟡 Intent: JSON "null" values for known members would otherwise leak nulls into non-nullable properties.
    private static AppSettings Normalize(AppSettings settings)
    {
        var general = settings.General ?? new GeneralSettings();
        return settings with
        {
            General = general with { Holidays = general.Holidays ?? [] },
            Sections = settings.Sections ?? [],
        };
    }
}
