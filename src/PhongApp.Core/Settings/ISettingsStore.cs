namespace PhongApp.Core.Settings;

/// <summary>Loads and saves %AppData%\PhongApp\settings.json.</summary>
public interface ISettingsStore
{
    AppSettings Current { get; }

    /// <summary>Vietnamese message when settings.json could not be read (defaults were used); otherwise null.</summary>
    string? LoadError { get; }

    /// <summary>Atomically replaces settings.json and raises <see cref="Changed"/>.</summary>
    void Save(AppSettings settings);

    /// <summary>Reads a module section; returns <c>new T()</c> when the key is missing.</summary>
    T GetSection<T>(string key)
        where T : class, new();

    /// <summary>Replaces one module section, keeps everything else, then saves.</summary>
    void SaveSection<T>(string key, T section)
        where T : class;

    event EventHandler<AppSettings>? Changed;
}
