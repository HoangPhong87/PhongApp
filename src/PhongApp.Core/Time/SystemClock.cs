namespace PhongApp.Core.Time;

public sealed class SystemClock : IClock
{
    // 🔵 Intent: The single production wrapper around DateTime.Now (local time); everything else injects IClock.
    public DateTime Now => DateTime.Now;
}
