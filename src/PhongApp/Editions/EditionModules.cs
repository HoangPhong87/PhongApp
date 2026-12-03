using PhongApp.Modules.DailyReport;

namespace PhongApp.Editions;

/// <summary>The only place that lists the modules of each edition.</summary>
public static class EditionModules
{
    // 🔵 Intent: Both editions ship DailyReport in the MVP. Personal-only modules are added inside #if PERSONAL,
    //    with a ProjectReference conditioned on '$(Edition)'=='Personal'.
    public static IEnumerable<Type> Modules()
    {
        yield return typeof(DailyReportModule);
    }
}
