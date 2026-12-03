namespace PhongApp.Core.Platform;

/// <summary>System power notifications the scheduler needs.</summary>
public interface IPowerEvents
{
    /// <summary>Raised after the machine wakes from sleep or hibernation.</summary>
    event EventHandler? Resumed;
}
