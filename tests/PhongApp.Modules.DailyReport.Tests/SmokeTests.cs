using PhongApp.Modules.DailyReport;

namespace PhongApp.Modules.DailyReport.Tests;

public class SmokeTests
{
    [Fact]
    public void AssemblyLoads_Smoke()
    {
        var assembly = typeof(DailyReportAssemblyMarker).Assembly;

        Assert.Equal("PhongApp.Modules.DailyReport", assembly.GetName().Name);
    }
}
