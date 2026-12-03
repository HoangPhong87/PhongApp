namespace PhongApp.Core.Settings;

/// <summary>Loads and saves %AppData%\PhongApp\state.json.</summary>
public interface IStateStore
{
    AppState Current { get; }

    void Save(AppState state);
}
