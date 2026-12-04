using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Views;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Logic of the "Báo cáo hàng ngày" tab (S2): the F4 settings form, template preview and pickers.</summary>
public sealed partial class DailyReportSettingsViewModel : ObservableObject
{
    private const string TemplateFileFilter = "Excel (*.xlsx)|*.xlsx";
    private const string PreviewError = "Không tạo được xem trước: template phải chứa {tickets} và mẫu câu phải chứa {ticket}";

    private static readonly DailyReportData _sampleReport =
        new(new DateOnly(2026, 1, 5), [new ReportEntry("#100001", 4m), new ReportEntry("#100002", 4m)]);

    private readonly IDailyReportSettingsAccessor _settings;
    private readonly IReportFormatter _formatter;
    private readonly IFileDialogService _dialogs;
    private readonly IReportPopupLauncher _launcher;
    private readonly IUserNotifier _notifier;

    // 🟡 Intent: Ports only, so the tab is tested without WPF; IGoogleAuthService is added in task 023.
    public DailyReportSettingsViewModel(
        IDailyReportSettingsAccessor settings,
        IReportFormatter formatter,
        IFileDialogService dialogs,
        IReportPopupLauncher launcher,
        IUserNotifier notifier)
    {
        _settings = settings;
        _formatter = formatter;
        _dialogs = dialogs;
        _launcher = launcher;
        _notifier = notifier;
        SpreadsheetUrl = "";
        PersonName = "";
        TabNameFormat = "";
        HeaderRowText = "";
        NameColumn = "";
        DateHeaderFormat = "";
        Template = "";
        TicketSentenceTemplate = "";
        ExcelFolder = "";
        FileNamePattern = "";
        TemplateFilePath = "";
        DefaultProjectName = "";
        TemplatePreview = "";
    }

#pragma warning disable CA1056 // Edited as typed text; parsed by SpreadsheetUrlParser on save.
    [ObservableProperty]
    public partial string SpreadsheetUrl { get; set; }
#pragma warning restore CA1056

    [ObservableProperty]
    public partial string PersonName { get; set; }

    [ObservableProperty]
    public partial string TabNameFormat { get; set; }

    /// <summary>Text of the header row number, parsed on save.</summary>
    [ObservableProperty]
    public partial string HeaderRowText { get; set; }

    [ObservableProperty]
    public partial string NameColumn { get; set; }

    [ObservableProperty]
    public partial string DateHeaderFormat { get; set; }

    [ObservableProperty]
    public partial string Template { get; set; }

    [ObservableProperty]
    public partial string TicketSentenceTemplate { get; set; }

    [ObservableProperty]
    public partial string ExcelFolder { get; set; }

    [ObservableProperty]
    public partial string FileNamePattern { get; set; }

    [ObservableProperty]
    public partial string TemplateFilePath { get; set; }

    [ObservableProperty]
    public partial string DefaultProjectName { get; set; }

    /// <summary>The template rendered with sample tickets #100001 and #100002, or an error text.</summary>
    [ObservableProperty]
    public partial string TemplatePreview { get; set; }

    public ObservableCollection<SettingsError> Errors { get; } = [];

    // 🔵 Intent: Every field mirrors the stored settings; errors from a previous save are cleared.
    [RelayCommand]
    private void Load()
    {
        var current = _settings.Load();
        SpreadsheetUrl = current.Sheet.SpreadsheetUrl;
        PersonName = current.Sheet.PersonName;
        TabNameFormat = current.Sheet.TabNameFormat;
        HeaderRowText = current.Sheet.HeaderRow.ToString(CultureInfo.InvariantCulture);
        NameColumn = current.Sheet.NameColumn;
        DateHeaderFormat = current.Sheet.DateHeaderFormat;
        Template = current.Template;
        TicketSentenceTemplate = current.TicketSentenceTemplate;
        ExcelFolder = current.Excel.Folder;
        FileNamePattern = current.Excel.FileNamePattern;
        TemplateFilePath = current.Excel.TemplateFilePath;
        DefaultProjectName = current.Excel.DefaultProjectName;
        Errors.Clear();
    }

    // 🔵 Intent: Start from the latest stored settings (`with`), so fields owned elsewhere (ReminderTime) or not on
    //    this form are never overwritten; nothing is saved while any validation error remains.
    [RelayCommand]
    private void Save()
    {
        var current = _settings.Load();
        var updated = current with
        {
            Template = Template,
            TicketSentenceTemplate = TicketSentenceTemplate,
            Sheet = current.Sheet with
            {
                SpreadsheetUrl = SpreadsheetUrl.Trim(),
                PersonName = PersonName.Trim(),
                TabNameFormat = TabNameFormat.Trim(),
                HeaderRow = ParseHeaderRow(HeaderRowText),
                NameColumn = NameColumn.Trim(),
                DateHeaderFormat = DateHeaderFormat.Trim(),
            },
            Excel = current.Excel with
            {
                Folder = ExcelFolder.Trim(),
                FileNamePattern = FileNamePattern.Trim(),
                TemplateFilePath = TemplateFilePath.Trim(),
                DefaultProjectName = DefaultProjectName.Trim(),
            },
        };

        Errors.Clear();
        foreach (var error in DailyReportSettingsValidator.Validate(updated))
        {
            Errors.Add(error);
        }

        if (Errors.Count > 0)
        {
            return;
        }

        try
        {
            _settings.Save(updated);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _notifier.ShowError("Cài đặt", $"Không lưu được cài đặt: {ex.Message}");
            return;
        }

        _notifier.ShowInfo("Cài đặt", "Đã lưu cài đặt");
    }

    // 🔵 Intent: Folder picker; the user may append date parts such as {yyyy} by hand. Cancel keeps the value.
    [RelayCommand]
    private void PickExcelFolder()
    {
        if (_dialogs.PickFolder(NullIfEmpty(ExcelFolder)) is { } folder)
        {
            ExcelFolder = folder;
        }
    }

    [RelayCommand]
    private void PickTemplateFile()
    {
        if (_dialogs.PickFile(TemplateFileFilter, NullIfEmpty(TemplateFilePath)) is { } file)
        {
            TemplateFilePath = file;
        }
    }

    [RelayCommand]
    private void OpenReportPopup() => _launcher.ShowForToday();

    partial void OnTemplateChanged(string value) => UpdatePreview();

    partial void OnTicketSentenceTemplateChanged(string value) => UpdatePreview();

    // 🟡 Intent: An unparsable number becomes 0, so the validator reports the usual HeaderRow error.
    private static int ParseHeaderRow(string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var row) ? row : 0;

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private void UpdatePreview()
    {
        try
        {
            TemplatePreview = _formatter.FormatSheetText(_sampleReport, Template, TicketSentenceTemplate);
        }
        catch (ArgumentException)
        {
            TemplatePreview = PreviewError;
        }
    }
}
