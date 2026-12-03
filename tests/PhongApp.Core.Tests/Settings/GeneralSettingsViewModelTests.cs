using System.Text.Json;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PhongApp.Core.Platform;
using PhongApp.Core.Settings;

namespace PhongApp.Core.Tests.Settings;

public sealed class GeneralSettingsViewModelTests
{
    private static readonly DateOnly _dec25 = new(2026, 12, 25);
    private static readonly DateOnly _dec31 = new(2026, 12, 31);
    private static readonly DateOnly _jan01 = new(2027, 1, 1);

    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();
    private readonly IAutoStartService _autoStart = Substitute.For<IAutoStartService>();
    private readonly IReportTimeSetting _reportTime = Substitute.For<IReportTimeSetting>();

    public GeneralSettingsViewModelTests()
    {
        _settings.Current.Returns(new AppSettings
        {
            General = new GeneralSettings { Holidays = [_jan01, _dec31] },
        });
        _reportTime.GetReminderTime().Returns(new TimeOnly(17, 30));
    }

    [Fact]
    public void Load_ReadsAutoStartReminderTimeAndSortedHolidays()
    {
        _autoStart.IsEnabled().Returns(true);
        var vm = CreateLoaded();

        Assert.True(vm.StartWithWindows);
        Assert.Equal("17:30", vm.ReminderTimeText);
        Assert.Equal([_dec31, _jan01], vm.Holidays);
        Assert.Null(vm.ErrorMessage);
    }

    [Fact]
    public void AddHoliday_DateAlreadyListed_ShowsErrorAndKeepsList()
    {
        var vm = CreateLoaded();
        vm.NewHolidayDate = new DateTime(2026, 12, 31);

        vm.AddHolidayCommand.Execute(null);

        Assert.Equal([_dec31, _jan01], vm.Holidays);
        Assert.Equal("Ngày đã có trong danh sách", vm.ErrorMessage);
    }

    [Fact]
    public void AddHoliday_NewDate_InsertsInSortedPosition()
    {
        var vm = CreateLoaded();
        vm.NewHolidayDate = new DateTime(2026, 12, 25);

        vm.AddHolidayCommand.Execute(null);

        Assert.Equal([_dec25, _dec31, _jan01], vm.Holidays);
        Assert.Null(vm.ErrorMessage);
        Assert.Null(vm.NewHolidayDate);
    }

    [Fact]
    public void AddHoliday_NoDateSelected_ShowsError()
    {
        var vm = CreateLoaded();

        vm.AddHolidayCommand.Execute(null);

        Assert.Equal([_dec31, _jan01], vm.Holidays);
        Assert.Equal("Hãy chọn ngày nghỉ", vm.ErrorMessage);
    }

    [Fact]
    public void RemoveHoliday_ListedDate_RemovesIt()
    {
        var vm = CreateLoaded();

        vm.RemoveHolidayCommand.Execute(_dec31);

        Assert.Equal([_jan01], vm.Holidays);
    }

    [Theory]
    [InlineData("25:00")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("17:3")]
    public void Save_InvalidReminderTime_SetsErrorAndWritesNothing(string text)
    {
        var vm = CreateLoaded();
        vm.ReminderTimeText = text;

        vm.SaveCommand.Execute(null);

        Assert.Equal("Giờ nhắc không hợp lệ (định dạng HH:mm, ví dụ 17:30)", vm.ErrorMessage);
        Assert.Null(vm.StatusMessage);
        _settings.DidNotReceiveWithAnyArgs().Save(default!);
        _reportTime.DidNotReceiveWithAnyArgs().SetReminderTime(default);
        _autoStart.DidNotReceive().Enable();
        _autoStart.DidNotReceive().Disable();
    }

    [Fact]
    public void Save_ValidInput_AppliesEverything()
    {
        var vm = CreateLoaded();
        vm.ReminderTimeText = "17:45";
        vm.StartWithWindows = true;
        vm.NewHolidayDate = new DateTime(2026, 12, 25);
        vm.AddHolidayCommand.Execute(null);

        vm.SaveCommand.Execute(null);

        _reportTime.Received(1).SetReminderTime(new TimeOnly(17, 45));
        _autoStart.Received(1).Enable();
        _settings.Received(1).Save(Arg.Is<AppSettings>(s =>
            s.General.StartWithWindows && s.General.Holidays.SequenceEqual(new[] { _dec25, _dec31, _jan01 })));
        Assert.Equal("Đã lưu cài đặt", vm.StatusMessage);
        Assert.Null(vm.ErrorMessage);
    }

    [Fact]
    public void Save_KeepsModuleSectionsOfCurrentSettings()
    {
        var section = JsonSerializer.SerializeToElement(new { reminderTime = "17:30" });
        _settings.Current.Returns(new AppSettings { Sections = new() { ["dailyReport"] = section } });
        var vm = CreateLoaded();

        vm.SaveCommand.Execute(null);

        _settings.Received(1).Save(Arg.Is<AppSettings>(s => s.Sections.ContainsKey("dailyReport")));
    }

    [Fact]
    public void Save_StartWithWindowsOff_DisablesAutoStart()
    {
        _autoStart.IsEnabled().Returns(true);
        var vm = CreateLoaded();
        vm.StartWithWindows = false;

        vm.SaveCommand.Execute(null);

        _autoStart.Received(1).Disable();
        _autoStart.DidNotReceive().Enable();
    }

    [Fact]
    public void Save_SingleDigitHour_IsAccepted()
    {
        var vm = CreateLoaded();
        vm.ReminderTimeText = "8:05";

        vm.SaveCommand.Execute(null);

        _reportTime.Received(1).SetReminderTime(new TimeOnly(8, 5));
        Assert.Null(vm.ErrorMessage);
    }

    [Fact]
    public void Save_AutoStartFails_ReportsErrorButKeepsOtherSettings()
    {
        _autoStart.When(a => a.Enable()).Throw(new UnauthorizedAccessException("denied"));
        var vm = CreateLoaded();
        vm.StartWithWindows = true;

        vm.SaveCommand.Execute(null);

        _settings.ReceivedWithAnyArgs(1).Save(default!);
        Assert.StartsWith("Không thay đổi được chế độ khởi động cùng Windows", vm.ErrorMessage, StringComparison.Ordinal);
        Assert.Null(vm.StatusMessage);
    }

    [Fact]
    public void Save_SettingsWriteFails_ReportsError()
    {
        _settings.When(s => s.Save(Arg.Any<AppSettings>())).Throw(new IOException("disk full"));
        var vm = CreateLoaded();

        vm.SaveCommand.Execute(null);

        Assert.StartsWith("Không lưu được cài đặt", vm.ErrorMessage, StringComparison.Ordinal);
        Assert.Null(vm.StatusMessage);
        _autoStart.DidNotReceive().Enable();
        _autoStart.DidNotReceive().Disable();
    }

    private GeneralSettingsViewModel CreateLoaded()
    {
        var vm = new GeneralSettingsViewModel(_settings, _autoStart, _reportTime);
        vm.LoadCommand.Execute(null);
        return vm;
    }
}
