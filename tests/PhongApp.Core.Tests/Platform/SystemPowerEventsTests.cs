using PhongApp.Core.Platform;

namespace PhongApp.Core.Tests.Platform;

// Resume itself cannot be simulated; it is checked manually (MC-D, sleep/resume).
public sealed class SystemPowerEventsTests
{
    [Fact]
    public void Dispose_CalledTwice_DoesNotThrow()
    {
        var events = new SystemPowerEvents();
        events.Resumed += (_, _) => { };

        var ex = Record.Exception(() =>
        {
            events.Dispose();
            events.Dispose();
        });

        Assert.Null(ex);
    }
}
