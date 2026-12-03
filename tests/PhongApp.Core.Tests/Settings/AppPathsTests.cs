using System.IO;
using PhongApp.Core.Settings;

namespace PhongApp.Core.Tests.Settings;

public sealed class AppPathsTests
{
    [Fact]
    public void FromEnvironment_UsesAppDataAndLocalAppDataPhongAppFolders()
    {
        var paths = AppPaths.FromEnvironment();

        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PhongApp"),
            paths.RoamingDir);
        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhongApp"),
            paths.LocalDir);
    }

    [Fact]
    public void Files_AreUnderExpectedRoots()
    {
        var paths = new AppPaths(@"C:\r", @"C:\l");

        Assert.Equal(@"C:\r\settings.json", paths.SettingsFile);
        Assert.Equal(@"C:\r\state.json", paths.StateFile);
        Assert.Equal(@"C:\l\logs", paths.LogsDir);
        Assert.Equal(@"C:\l\backups", paths.BackupsDir);
    }
}
