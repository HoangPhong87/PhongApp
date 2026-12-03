namespace PhongApp.Core.Platform;

/// <summary>Start PhongApp when the user signs in to Windows.</summary>
public interface IAutoStartService
{
    bool IsEnabled();

    void Enable();

    /// <summary>No-op when autostart is already off.</summary>
    void Disable();
}
