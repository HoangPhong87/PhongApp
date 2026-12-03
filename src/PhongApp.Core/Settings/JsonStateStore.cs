namespace PhongApp.Core.Settings;

public sealed class JsonStateStore : IStateStore
{
    private readonly IAppPaths _paths;
    private readonly Lock _gate = new();
    private AppState _current;

    // 🟡 Intent: State is disposable data; a corrupt file silently resets to defaults (the file is quarantined by JsonFile).
    public JsonStateStore(IAppPaths paths)
    {
        _paths = paths;
        _current = JsonFile.Read<AppState>(paths.StateFile).Value ?? new AppState();
    }

    public AppState Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    // 🔵 Intent: Same atomic write as settings (task 002).
    public void Save(AppState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        lock (_gate)
        {
            JsonFile.Write(_paths.StateFile, state);
            _current = state;
        }
    }
}
