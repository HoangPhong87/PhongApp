using System.Text.Json;
using PhongApp.Core.Settings;

namespace PhongApp.Modules.DailyReport.Settings;

public sealed class DailyReportSettingsAccessor : IDailyReportSettingsAccessor
{
    private readonly ISettingsStore _store;

    // 🟡 Intent: Forward the store's Changed so the scheduler reacts to the reminder time and holidays (singleton,
    //    same lifetime as the store, so no unsubscribe is needed).
    public DailyReportSettingsAccessor(ISettingsStore store)
    {
        _store = store;
        _store.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Changed;

    // 🟡 Intent: An unreadable section (e.g. "25:00") falls back to defaults instead of crashing the module;
    //    JSON nulls are replaced by defaults so callers never see null members.
    public DailyReportSettings Load()
    {
        try
        {
            return Normalize(_store.GetSection<DailyReportSettings>(DailyReportSettings.SectionKey));
        }
        catch (JsonException)
        {
            return new DailyReportSettings();
        }
    }

    // 🔵 Intent: Stored through ISettingsStore.SaveSection, so other sections survive and Changed fires once.
    public void Save(DailyReportSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _store.SaveSection(DailyReportSettings.SectionKey, Normalize(settings));
    }

    private static DailyReportSettings Normalize(DailyReportSettings settings)
    {
        var sheet = settings.Sheet ?? new SheetSettings();
        var excel = settings.Excel ?? new ExcelSettings();
        var sheetDefaults = new SheetSettings();
        var excelDefaults = new ExcelSettings();
        return settings with
        {
            Template = settings.Template ?? DailyReportSettings.DefaultTemplate,
            TicketSentenceTemplate = settings.TicketSentenceTemplate ?? DailyReportSettings.DefaultTicketSentenceTemplate,
            Sheet = sheet with
            {
                SpreadsheetUrl = sheet.SpreadsheetUrl ?? "",
                PersonName = sheet.PersonName ?? "",
                TabNameFormat = sheet.TabNameFormat ?? sheetDefaults.TabNameFormat,
                NameColumn = sheet.NameColumn ?? sheetDefaults.NameColumn,
                DateHeaderFormat = sheet.DateHeaderFormat ?? sheetDefaults.DateHeaderFormat,
            },
            Excel = excel with
            {
                Folder = excel.Folder ?? "",
                FileNamePattern = excel.FileNamePattern ?? excelDefaults.FileNamePattern,
                TemplateFilePath = excel.TemplateFilePath ?? "",
                DefaultProjectName = excel.DefaultProjectName ?? "",
                WorksheetName = excel.WorksheetName ?? excelDefaults.WorksheetName,
                YearCell = excel.YearCell ?? excelDefaults.YearCell,
                MonthCell = excel.MonthCell ?? excelDefaults.MonthCell,
                TaskColumn = excel.TaskColumn ?? excelDefaults.TaskColumn,
                ProjectColumn = excel.ProjectColumn ?? excelDefaults.ProjectColumn,
                FirstDayColumn = excel.FirstDayColumn ?? excelDefaults.FirstDayColumn,
                TotalRowLabel = excel.TotalRowLabel ?? excelDefaults.TotalRowLabel,
            },
        };
    }
}
