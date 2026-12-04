using NSubstitute;
using PhongApp.Core.Settings;
using PhongApp.Core.Time;
using PhongApp.Modules.DailyReport.Excel;
using PhongApp.Modules.DailyReport.Tests.Excel.Fixtures;

namespace PhongApp.Modules.DailyReport.Tests.Excel;

public sealed class ExcelBackupServiceTests : IDisposable
{
    private readonly TempDir _temp = new();
    private readonly IClock _clock = Substitute.For<IClock>();
    private readonly IAppPaths _paths = Substitute.For<IAppPaths>();
    private readonly ExcelBackupService _service;
    private DateTime _now = new(2026, 11, 3, 17, 31, 2);

    public ExcelBackupServiceTests()
    {
        _paths.BackupsDir.Returns(_temp.Combine("backups"));
        _clock.Now.Returns(_ => _now);
        _service = new ExcelBackupService(_paths, _clock);
    }

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Backup_CopiesWithTimestampNameAndSameBytes()
    {
        var source = WriteSource("a.xlsx", [1, 2, 3, 4]);

        var backup = _service.Backup(source);

        Assert.Equal(_temp.Combine("backups", "a_20261103_173102.xlsx"), backup);
        Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(backup));
    }

    [Fact]
    public void Backup_ElevenTimes_KeepsTenNewestOfThatFileOnly()
    {
        var a = WriteSource("a.xlsx", [1]);
        var b = WriteSource("b.xlsx", [2]);
        var ab = WriteSource("a_b.xlsx", [3]);
        _service.Backup(b);
        _service.Backup(ab);

        var created = new List<string>();
        for (var i = 0; i < 11; i++)
        {
            _now = _now.AddMinutes(1);
            created.Add(_service.Backup(a));
        }

        var remaining = Directory.GetFiles(_temp.Combine("backups"), "a_2*.xlsx").Select(Path.GetFileName).Order().ToList();
        Assert.Equal(10, remaining.Count);
        Assert.DoesNotContain(Path.GetFileName(created[0]), remaining);
        Assert.Contains(Path.GetFileName(created[10]), remaining);
        Assert.Single(Directory.GetFiles(_temp.Combine("backups"), "b_*.xlsx"));
        Assert.Single(Directory.GetFiles(_temp.Combine("backups"), "a_b_*.xlsx"));
    }

    [Fact]
    public void Backup_SameSecondTwice_KeepsBoth()
    {
        var source = WriteSource("a.xlsx", [1]);

        var first = _service.Backup(source);
        File.WriteAllBytes(source, [9]);
        var second = _service.Backup(source);

        Assert.NotEqual(first, second);
        Assert.Equal([1], File.ReadAllBytes(first));
        Assert.Equal([9], File.ReadAllBytes(second));
    }

    [Fact]
    public void Backup_MissingSource_Throws() =>
        Assert.Throws<FileNotFoundException>(() => _service.Backup(_temp.Combine("missing.xlsx")));

    private string WriteSource(string name, byte[] bytes)
    {
        var path = _temp.Combine(name);
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
