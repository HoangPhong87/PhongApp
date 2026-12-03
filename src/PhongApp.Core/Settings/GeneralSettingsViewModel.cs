using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Security;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhongApp.Core.Platform;

namespace PhongApp.Core.Settings;

/// <summary>Logic of the general "Cài đặt" tab: autostart, reminder time, holidays.</summary>
public sealed partial class GeneralSettingsViewModel : ObservableObject
{
    private static readonly string[] _timeFormats = ["H:mm", "HH:mm"];

    private readonly ISettingsStore _settings;
    private readonly IAutoStartService _autoStart;
    private readonly IReportTimeSetting _reportTime;

    // 🟡 Intent: Collaborators are ports so the ViewModel is tested with substitutes (decision Q5).
    public GeneralSettingsViewModel(ISettingsStore settings, IAutoStartService autoStart, IReportTimeSetting reportTime)
    {
        _settings = settings;
        _autoStart = autoStart;
        _reportTime = reportTime;
        ReminderTimeText = "17:30";
    }

    [ObservableProperty]
    public partial bool StartWithWindows { get; set; }

    [ObservableProperty]
    public partial string ReminderTimeText { get; set; }

    /// <summary>Bound to a DatePicker (which uses DateTime?).</summary>
    [ObservableProperty]
    public partial DateTime? NewHolidayDate { get; set; }

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    [ObservableProperty]
    public partial string? StatusMessage { get; set; }

    /// <summary>Sorted ascending, no duplicates.</summary>
    public ObservableCollection<DateOnly> Holidays { get; } = [];

    // 🟡 Intent: Autostart state comes from the registry (the source of truth), not from settings.json.
    [RelayCommand]
    private void Load()
    {
        StartWithWindows = _autoStart.IsEnabled();
        ReminderTimeText = _reportTime.GetReminderTime().ToString("HH:mm", CultureInfo.InvariantCulture);
        Holidays.Clear();
        foreach (var day in _settings.Current.General.Holidays.Distinct().Order())
        {
            Holidays.Add(day);
        }

        ClearMessages();
    }

    // 🔵 Intent: No duplicates; insert at the sorted position so the list never needs re-sorting.
    [RelayCommand]
    private void AddHoliday()
    {
        StatusMessage = null;
        if (NewHolidayDate is not { } picked)
        {
            ErrorMessage = "Hãy chọn ngày nghỉ";
            return;
        }

        var day = DateOnly.FromDateTime(picked);
        if (Holidays.Contains(day))
        {
            ErrorMessage = "Ngày đã có trong danh sách";
            return;
        }

        var index = 0;
        while (index < Holidays.Count && Holidays[index] < day)
        {
            index++;
        }

        Holidays.Insert(index, day);
        NewHolidayDate = null;
        ErrorMessage = null;
    }

    // 🔵 Intent: Remove from the pending list; persisted on Save.
    [RelayCommand]
    private void RemoveHoliday(DateOnly day)
    {
        Holidays.Remove(day);
        StatusMessage = null;
    }

    // 🔵 Intent: Validate first and write nothing on invalid input; general settings are saved with `with` so module
    //    sections survive. 🟡 Autostart is applied last: a registry failure is reported but does not undo the save.
    [RelayCommand]
    private void Save()
    {
        ClearMessages();
        if (!TimeOnly.TryParseExact(ReminderTimeText?.Trim(), _timeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            ErrorMessage = "Giờ nhắc không hợp lệ (định dạng HH:mm, ví dụ 17:30)";
            return;
        }

        try
        {
            _reportTime.SetReminderTime(time);
            var current = _settings.Current;
            _settings.Save(current with
            {
                General = current.General with { StartWithWindows = StartWithWindows, Holidays = [.. Holidays] },
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"Không lưu được cài đặt: {ex.Message}";
            return;
        }

        try
        {
            if (StartWithWindows)
            {
                _autoStart.Enable();
            }
            else
            {
                _autoStart.Disable();
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException or InvalidOperationException)
        {
            ErrorMessage = $"Không thay đổi được chế độ khởi động cùng Windows: {ex.Message}";
            return;
        }

        ReminderTimeText = time.ToString("HH:mm", CultureInfo.InvariantCulture);
        StatusMessage = "Đã lưu cài đặt";
    }

    private void ClearMessages()
    {
        ErrorMessage = null;
        StatusMessage = null;
    }
}
