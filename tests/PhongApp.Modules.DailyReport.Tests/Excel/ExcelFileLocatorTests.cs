using PhongApp.Modules.DailyReport.Excel;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Tests.Excel.Fixtures;

namespace PhongApp.Modules.DailyReport.Tests.Excel;

public sealed class ExcelFileLocatorTests : IDisposable
{
    private readonly TempDir _temp = new();
    private readonly ExcelFileLocator _locator = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void ResolveFilePath_YearFolderAndMonthPattern_Replaced()
    {
        var settings = Settings(_temp.Combine("R", "{yyyy}"), "作業報告書_{yyyyMM}_X.xlsx");

        var path = _locator.ResolveFilePath(new DateOnly(2026, 11, 3), settings);

        Assert.Equal(_temp.Combine("R", "2026", "作業報告書_202611_X.xlsx"), path);
    }

    [Fact]
    public void ResolveFilePath_NextYear_UsesReportDate()
    {
        var settings = Settings(_temp.Combine("R", "{yyyy}"), "作業報告書_{yyyyMM}_X.xlsx");

        var path = _locator.ResolveFilePath(new DateOnly(2027, 1, 5), settings);

        Assert.Equal(_temp.Combine("R", "2027", "作業報告書_202701_X.xlsx"), path);
    }

    [Fact]
    public void ResolveFilePath_MonthPlaceholder_Replaced()
    {
        var path = _locator.ResolveFilePath(new DateOnly(2026, 3, 9), Settings(_temp.Combine("{yyyy}", "{MM}"), "t_{MM}.xlsx"));

        Assert.Equal(_temp.Combine("2026", "03", "t_03.xlsx"), path);
    }

    [Fact]
    public void ResolveFilePath_EnvironmentVariables_Expanded()
    {
        var path = _locator.ResolveFilePath(new DateOnly(2026, 11, 3), Settings(@"%TEMP%\r", "t_{yyyyMM}.xlsx"));

        Assert.Equal(Path.Combine(Environment.ExpandEnvironmentVariables("%TEMP%"), "r", "t_202611.xlsx"), path);
        Assert.DoesNotContain('%', path);
    }

    [Fact]
    public void ResolveFilePath_ExtraSpaces_Trimmed()
    {
        var path = _locator.ResolveFilePath(new DateOnly(2026, 11, 3), Settings("  " + _temp.Path + "  ", " t.xlsx "));

        Assert.Equal(_temp.Combine("t.xlsx"), path);
    }

    [Theory]
    [InlineData("a|b_{yyyyMM}.xlsx")]
    [InlineData("sub\\t_{yyyyMM}.xlsx")]
    [InlineData("t_{HH}.xlsx")]
    [InlineData("")]
    public void ResolveFilePath_InvalidPattern_Throws(string pattern) =>
        Assert.Throws<ArgumentException>(() => _locator.ResolveFilePath(new DateOnly(2026, 11, 3), Settings(_temp.Path, pattern)));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("C:\\a|b")]
    public void ResolveFilePath_InvalidFolder_Throws(string folder) =>
        Assert.Throws<ArgumentException>(() => _locator.ResolveFilePath(new DateOnly(2026, 11, 3), Settings(folder, "t.xlsx")));

    private static ExcelSettings Settings(string folder, string pattern) => new() { Folder = folder, FileNamePattern = pattern };
}
