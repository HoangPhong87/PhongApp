namespace PhongApp.Core.Time;

/// <summary>The only source of the current time; never call DateTime.Now directly.</summary>
public interface IClock
{
    /// <summary>Current local time.</summary>
    DateTime Now { get; }
}
