using System.Globalization;
using System.Text.Json;
using PhongApp.Core.Settings;

namespace PhongApp.Modules.DailyReport.Settings;

// 🟡 Intent: Interim bridge so the "Cài đặt" tab works before task 009. It edits only "dailyReport.reminderTime"
//    on the raw section and keeps every other field. Task 009 replaces it with ReportTimeSetting(accessor).
internal sealed class InterimReportTimeSetting(ISettingsStore store) : IReportTimeSetting
{
    private const string SectionKey = "dailyReport";
    private const string FieldName = "reminderTime";
    private const string Format = "HH:mm";
    private static readonly TimeOnly _default = new(17, 30);

    public TimeOnly GetReminderTime()
    {
        var section = store.GetSection<Dictionary<string, JsonElement>>(SectionKey);
        var text = section.TryGetValue(FieldName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
        return TimeOnly.TryParseExact(text, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : _default;
    }

    public void SetReminderTime(TimeOnly time)
    {
        var section = store.GetSection<Dictionary<string, JsonElement>>(SectionKey);
        section[FieldName] = JsonSerializer.SerializeToElement(time.ToString(Format, CultureInfo.InvariantCulture));
        store.SaveSection(SectionKey, section);
    }
}
