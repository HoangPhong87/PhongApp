using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Tests.TestSupport;

namespace PhongApp.Modules.DailyReport.Tests.GoogleSheets;

public sealed class LeftoverGoogleFilesTests : IDisposable
{
    private readonly TempAppDirectory _dir = new();
    private readonly LeftoverGoogleFiles _cleaner;

    public LeftoverGoogleFilesTests()
    {
        Directory.CreateDirectory(_dir.Paths.RoamingDir);
        _cleaner = new LeftoverGoogleFiles(_dir.Paths, NullLogger<LeftoverGoogleFiles>.Instance);
    }

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Delete_BothFilesPresent_DeletesBoth()
    {
        var client = Write("google-client.dat");
        var token = Write("google-token.dat");

        Assert.Equal(2, _cleaner.Delete());

        Assert.False(File.Exists(client));
        Assert.False(File.Exists(token));
    }

    [Fact]
    public void Delete_OtherFiles_LeftAlone()
    {
        var settings = Write("settings.json");
        var state = Write("state.json");
        var other = Write("google-other.dat");

        Assert.Equal(0, _cleaner.Delete());

        Assert.True(File.Exists(settings));
        Assert.True(File.Exists(state));
        Assert.True(File.Exists(other));
    }

    [Fact]
    public void Delete_NoRoamingFolder_NothingDeleted()
    {
        _dir.Dispose();

        Assert.Equal(0, _cleaner.Delete());
    }

    [Fact]
    public void Delete_FileLocked_SkippedWithoutThrowing()
    {
        var token = Write("google-token.dat");
        var client = Write("google-client.dat");
        using (new FileStream(token, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal(1, _cleaner.Delete());
        }

        Assert.True(File.Exists(token));
        Assert.False(File.Exists(client));
    }

    private string Write(string name)
    {
        var path = Path.Combine(_dir.Paths.RoamingDir, name);
        File.WriteAllText(path, "x");
        return path;
    }
}
