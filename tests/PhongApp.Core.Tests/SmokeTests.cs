using PhongApp.Core;

namespace PhongApp.Core.Tests;

public class SmokeTests
{
    [Fact]
    public void AssemblyLoads_Smoke()
    {
        var assembly = typeof(CoreAssemblyMarker).Assembly;

        Assert.Equal("PhongApp.Core", assembly.GetName().Name);
    }
}
