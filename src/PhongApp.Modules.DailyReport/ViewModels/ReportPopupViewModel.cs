using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Submit;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Logic of the daily report popup: rows, inline validation, live preview, total and draft.</summary>
public sealed partial class ReportPopupViewModel : ObservableObject
{
    private readonly IReportFormatter _formatter;
    private readonly IDailyReportSettingsAccessor _settings;
    private readonly IDailyReportSubmitter _submitter;
    private readonly IReportDraftStore _drafts;
    private readonly HashSet<ReportEntryRowViewModel> _subscribed = [];
    private DailyReportSettings _settingsSnapshot;
    private EntryValidationResult _validation = new([], null, []);
    private DateOnly _reportDate;
    private string _title = "";

    // 🟡 Intent: Collaborators are ports so the popup is tested without WPF. IClipboard / IUserNotifier are
    //    part of the constructor contract now and are used by the submit result flow (task 025).
    public ReportPopupViewModel(
        IReportFormatter formatter,
        IDailyReportSettingsAccessor settings,
        IDailyReportSubmitter submitter,
        IReportDraftStore drafts,
        IClipboard clipboard,
        IUserNotifier notifier)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(notifier);
        _formatter = formatter;
        _settings = settings;
        _submitter = submitter;
        _drafts = drafts;
        _settingsSnapshot = settings.Load();
        PreviewSheetText = "";
        PreviewExcelSummary = "";
        TotalText = "0:00";
        Rows.CollectionChanged += OnRowsChanged;
    }

    public event EventHandler? CloseRequested;

    public DateOnly ReportDate
    {
        get => _reportDate;
        private set => SetProperty(ref _reportDate, value);
    }

    /// <summary>E.g. "Báo cáo ngày 2026-12-03 (Thu)".</summary>
    public string Title
    {
        get => _title;
        private set => SetProperty(ref _title, value);
    }

    public ObservableCollection<ReportEntryRowViewModel> Rows { get; } = [];

    [ObservableProperty]
    public partial string PreviewSheetText { get; set; }

    [ObservableProperty]
    public partial string PreviewExcelSummary { get; set; }

    [ObservableProperty]
    public partial string TotalText { get; set; }

    [ObservableProperty]
    public partial string? FormError { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial bool IsSubmitting { get; set; }

    // 🔵 Intent: Restore the draft of the same day, otherwise start with one empty row; settings are snapshotted
    //    here so the preview matches what will be submitted.
    public void Initialize(DateOnly date)
    {
        _settingsSnapshot = _settings.Load();
        ReportDate = date;
        Title = string.Create(CultureInfo.InvariantCulture, $"Báo cáo ngày {date:yyyy-MM-dd} ({date:ddd})");

        Rows.Clear();
        var draft = _drafts.Find(date);
        if (draft is null || draft.Rows.Count == 0)
        {
            Rows.Add(new ReportEntryRowViewModel());
        }
        else
        {
            foreach (var input in draft.Rows)
            {
                Rows.Add(new ReportEntryRowViewModel { Ticket = input.Ticket, HoursText = input.HoursText });
            }
        }

        Recompute();
    }

    [RelayCommand]
    private void AddRow() => Rows.Add(new ReportEntryRowViewModel());

    [RelayCommand]
    private void RemoveRow(ReportEntryRowViewModel? row)
    {
        if (row is not null)
        {
            Rows.Remove(row);
        }
    }

    private bool CanSubmit() => _validation.IsValid && !IsSubmitting;

    // 🟡 Intent: Minimal submit so the command contract exists; result handling (dialogs, retry, draft clearing)
    //    is implemented in task 025.
    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private async Task SubmitAsync(CancellationToken ct)
    {
        IsSubmitting = true;
        try
        {
            await _submitter.SubmitAsync(new DailyReportData(ReportDate, _validation.Entries), ct).ConfigureAwait(true);
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    // 🟡 Intent: Keeps what was typed for the same day; also called by the window when it is closed with X.
    public void SaveDraft() => _drafts.Save(new ReportDraft(ReportDate, CurrentInputs()));

    // 🔵 Intent: Closing without submitting keeps what was typed (draft) for the same day.
    [RelayCommand]
    private void Cancel()
    {
        SaveDraft();
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private List<EntryInput> CurrentInputs() => [.. Rows.Select(r => new EntryInput(r.Ticket, r.HoursText))];

    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            // Clear() does not report the removed rows, so handlers are detached from the tracked set.
            DetachAll();
        }

        foreach (var row in e.OldItems?.OfType<ReportEntryRowViewModel>() ?? [])
        {
            Detach(row);
        }

        foreach (var row in e.NewItems?.OfType<ReportEntryRowViewModel>() ?? [])
        {
            row.PropertyChanged += OnRowPropertyChanged;
            _subscribed.Add(row);
        }

        Recompute();
    }

    private void Detach(ReportEntryRowViewModel row)
    {
        row.PropertyChanged -= OnRowPropertyChanged;
        _subscribed.Remove(row);
    }

    private void DetachAll()
    {
        foreach (var row in _subscribed.ToList())
        {
            Detach(row);
        }
    }

    // 🟡 Intent: Only user input triggers a recompute; error properties set by Recompute must not loop back.
    private void OnRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ReportEntryRowViewModel.Ticket) or nameof(ReportEntryRowViewModel.HoursText))
        {
            Recompute();
        }
    }

    // 🔵 Intent: Validation, inline errors, total, preview and CanExecute are derived from the rows on every change.
    //    🟡 A row nobody has typed in shows no inline error (it still blocks submit), so a fresh popup is not red.
    private void Recompute()
    {
        _validation = ReportEntryValidator.Validate(CurrentInputs());
        for (var i = 0; i < Rows.Count; i++)
        {
            var row = Rows[i];
            var error = _validation.RowErrors[i];
            row.TicketError = row.IsBlank ? null : error.TicketError;
            row.HoursError = row.IsBlank ? null : error.HoursError;
        }

        FormError = _validation.FormError;
        TotalText = HoursText.ToHmm(_validation.Entries.Sum(e => e.Hours));
        UpdatePreview();
        SubmitCommand.NotifyCanExecuteChanged();
    }

    private void UpdatePreview()
    {
        var report = new DailyReportData(ReportDate, _validation.Entries);
        try
        {
            PreviewSheetText = _formatter.FormatSheetText(report, _settingsSnapshot.Template, _settingsSnapshot.TicketSentenceTemplate);
        }
        catch (ArgumentException)
        {
            PreviewSheetText = "Không tạo được xem trước: template phải chứa {tickets} và mẫu câu phải chứa {ticket}";
        }

        PreviewExcelSummary = report.Entries.Count == 0 ? "" : _formatter.FormatExcelSummary(report);
    }
}
