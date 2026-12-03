using System.IO;
using PhongApp.Core.Settings;

namespace PhongApp.Modules.DailyReport.Tests.TestSupport;

/// <summary>Throwaway %AppData%/%LocalAppData% roots for tests that use the real JSON stores.</summary>
internal sealed class TempAppDirectory : IDisposable
{
    public TempAppDirectory()
    {
        Root = Path.Combine(Path.GetTempPath(), "PhongApp.Tests", Guid.NewGuid().ToString("N"));
        Paths = new AppPaths(Path.Combine(Root, "Roaming"), Path.Combine(Root, "Local"));
    }

    public string Root { get; }

    public AppPaths Paths { get; }

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}
