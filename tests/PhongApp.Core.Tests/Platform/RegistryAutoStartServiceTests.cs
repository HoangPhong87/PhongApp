using Microsoft.Win32;
using PhongApp.Core.Platform;

namespace PhongApp.Core.Tests.Platform;

public sealed class RegistryAutoStartServiceTests : IDisposable
{
    private const string ValueName = "PhongApp";
    private const string ExePath = @"C:\x\PhongApp.exe";

    private readonly string _parentKey = @"Software\PhongApp.Tests";
    private readonly string _runKey;

    public RegistryAutoStartServiceTests() => _runKey = $@"{_parentKey}\{Guid.NewGuid():N}";

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_runKey, throwOnMissingSubKey: false);
        using var parent = Registry.CurrentUser.OpenSubKey(_parentKey, writable: true);
        if (parent is { SubKeyCount: 0, ValueCount: 0 })
        {
            Registry.CurrentUser.DeleteSubKey(_parentKey, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void IsEnabled_NoValue_ReturnsFalse()
    {
        var service = new RegistryAutoStartService(ValueName, ExePath, _runKey);

        Assert.False(service.IsEnabled());
    }

    [Fact]
    public void Enable_WritesQuotedExecutablePath()
    {
        var service = new RegistryAutoStartService(ValueName, ExePath, _runKey);

        service.Enable();

        Assert.True(service.IsEnabled());
        using var key = Registry.CurrentUser.OpenSubKey(_runKey);
        Assert.Equal("\"C:\\x\\PhongApp.exe\"", key?.GetValue(ValueName));
    }

    [Fact]
    public void Disable_AfterEnable_RemovesValue()
    {
        var service = new RegistryAutoStartService(ValueName, ExePath, _runKey);
        service.Enable();

        service.Disable();

        Assert.False(service.IsEnabled());
    }

    [Fact]
    public void Disable_WhenAbsent_DoesNotThrow()
    {
        var service = new RegistryAutoStartService(ValueName, "", _runKey);

        var ex = Record.Exception(service.Disable);

        Assert.Null(ex);
        Assert.False(service.IsEnabled());
    }

    [Fact]
    public void Enable_EmptyExecutablePath_Throws()
    {
        var service = new RegistryAutoStartService(ValueName, "", _runKey);

        Assert.Throws<InvalidOperationException>(service.Enable);
        Assert.False(service.IsEnabled());
    }

    [Fact]
    public void DefaultRunKey_IsCurrentUserRunKey() =>
        Assert.Equal(@"Software\Microsoft\Windows\CurrentVersion\Run", RegistryAutoStartService.DefaultRunKey);
}
