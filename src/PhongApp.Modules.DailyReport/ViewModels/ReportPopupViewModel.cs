using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.Formatting;
using PhongApp.Modules.DailyReport.GoogleSheets;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Settings;
using PhongApp.Modules.DailyReport.Submit;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Logic of the daily report popup: rows, inline validation, live preview, total, draft and submit flow.</summary>
public sealed partial class ReportPopupViewModel : ObservableObject
{
    private const string NotifyTitle = "Báo cáo hàng ngày";

    private readonly IReportFormatter _formatter;
    private readonly IDailyReportSettingsAccessor _settings;
    private readonly IDailyReportSubmitter _submitter;
    private readonly IReportDraftStore _drafts;
    private readonly IClipboard _clipboard;
    private readonly IUserNotifier _notifier;
    private readonly IGoogleAuthService _auth;
    private readonly IFileDialogService _dialogs;
    private readonly ILogger<ReportPopupViewModel> _logger;
    private readonly HashSet<ReportEntryRowViewModel> _subscribed = [];
    private DailyReportSettings _settingsSnapshot;
    private EntryValidationResult _validation = new([], null, []);
    private DateOnly _reportDate;
    private string _title = "";

    // 🟡 Intent: Collaborators are ports so the popup is tested without WPF; the logger records unexpected submit errors.
    public ReportPopupViewModel(
        IReportFormatter formatter,
        IDailyReportSettingsAccessor settings,
        IDailyReportSubmitter submitter,
        IReportDraftStore drafts,
        IClipboard clipboard,
        IUserNotifier notifier,
        IGoogleAuthService auth,
        IFileDialogService dialogs,
        ILogger<ReportPopupViewModel> logger)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(notifier);
        ArgumentNullException.ThrowIfNull(auth);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(logger);
        _clipboard = clipboard;
        _notifier = notifier;
        _auth = auth;
        _dialogs = dialogs;
        _logger = logger;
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

    /// <summary>Non-null while the result dialog is shown (submit not fully successful).</summary>
    [ObservableProperty]
    public partial SubmitResultViewModel? Result { get; private set; }

    /// <summary>Non-null while the Google sign-in prompt is shown (a submit found Google not signed in or expired).</summary>
    [ObservableProperty]
    public partial GoogleSignInViewModel? SignIn { get; private set; }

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

    // 🔵 Intent: The report is captured once, so Retry / "Chỉ ghi Excel" write exactly what was submitted.
    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private Task SubmitAsync(CancellationToken ct)
    {
        var report = new DailyReportData(ReportDate, _validation.Entries);
        return RunAsync(report, c => _submitter.SubmitAsync(report, c), ct);
    }

    // 🔵 Intent: Success → notify, clear the draft, close; otherwise show the result dialog. Unexpected errors are
    //    logged and shown, and the popup (and any result dialog) stays as it was.
    //    🔵 (user-confirmed) Google not signed in / expired → the sign-in prompt first; after a successful sign-in
    //    the same action runs once more, so the user does not have to press Gửi again.
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design", "CA1031:Do not catch general exception types", Justification = "Any submit failure must keep the popup open.")]
    private async Task RunAsync(DailyReportData report, Func<CancellationToken, Task<SubmitResult>> action, CancellationToken ct)
    {
        if (IsSubmitting)
        {
            return;
        }

        IsSubmitting = true;
        try
        {
            var result = await action(ct).ConfigureAwait(true);
            if (NeedsGoogleSignIn(result) && await PromptSignInAsync().ConfigureAwait(true))
            {
                result = await action(ct).ConfigureAwait(true);
            }

            ShowOutcome(report, result);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Cancelled by the caller; nothing to show.
        }
        catch (Exception ex)
        {
            LogSubmitFailed(_logger, ex);
            _notifier.ShowError(NotifyTitle, $"Không gửi được báo cáo: {ex.Message}");
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    private static bool NeedsGoogleSignIn(SubmitResult result) =>
        result.Issues.Any(i => i.Target == IssueTarget.Sheet
            && i.Code is PrecheckIssueCode.GoogleNotSignedIn or PrecheckIssueCode.GoogleAuthExpired);

    private async Task<bool> PromptSignInAsync()
    {
        var prompt = new GoogleSignInViewModel(_auth, _dialogs);
        SignIn = prompt;
        try
        {
            return await prompt.Completion.ConfigureAwait(true);
        }
        finally
        {
            SignIn = null;
        }
    }

    private void ShowOutcome(DailyReportData report, SubmitResult result)
    {
        if (result.Outcome == SubmitOutcome.Success)
        {
            Result = null;
            _drafts.Clear();
            _notifier.ShowInfo(NotifyTitle, string.Create(CultureInfo.InvariantCulture, $"Đã gửi báo cáo ngày {report.Date:MM/dd}"));
            CloseRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        Result = new SubmitResultViewModel(
            result,
            _clipboard,
            ct => RunAsync(report, c => Retry(report, result, c), ct),
            ct => RunAsync(report, c => _submitter.SubmitExcelOnlyAsync(report, c), ct));
    }

    // 🔵 Intent: After a partial write only the failed part is retried; otherwise nothing was written, so submit again.
    private Task<SubmitResult> Retry(DailyReportData report, SubmitResult previous, CancellationToken ct) =>
        previous.Outcome == SubmitOutcome.PartiallyWritten
            ? _submitter.RetryFailedAsync(previous, report, ct)
            : _submitter.SubmitAsync(report, ct);

    partial void OnResultChanged(SubmitResultViewModel? oldValue, SubmitResultViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.CloseRequested -= OnResultCloseRequested;
        }

        if (newValue is not null)
        {
            newValue.CloseRequested += OnResultCloseRequested;
        }
    }

    // 🔵 Intent: Closing the result dialog returns to the popup with the rows kept.
    private void OnResultCloseRequested(object? sender, EventArgs e) => Result = null;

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

    [LoggerMessage(Level = LogLevel.Error, Message = "Submitting the daily report failed unexpectedly")]
    private static partial void LogSubmitFailed(ILogger logger, Exception exception);
}
