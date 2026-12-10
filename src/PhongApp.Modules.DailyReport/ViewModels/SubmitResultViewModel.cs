using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhongApp.Core.Ui;
using PhongApp.Modules.DailyReport.Models;
using PhongApp.Modules.DailyReport.Submit;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Result dialog after a submit that did not fully succeed: what was written, the issues, Copy and Retry.</summary>
public sealed partial class SubmitResultViewModel : ObservableObject
{
    private readonly SubmitResult _result;
    private readonly IClipboard _clipboard;
    private readonly Func<CancellationToken, Task> _retry;
    private readonly Func<CancellationToken, Task>? _excelOnly;

    // 🔵 Intent: Texts are derived once from the result; the popup decides what Retry / "Chỉ ghi Excel" do (callbacks)
    //    and replaces this ViewModel with a new one when a new result arrives.
    public SubmitResultViewModel(
        SubmitResult result,
        IClipboard clipboard,
        Func<CancellationToken, Task> retry,
        Func<CancellationToken, Task>? excelOnly = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(retry);
        _result = result;
        _clipboard = clipboard;
        _retry = retry;
        _excelOnly = excelOnly;

        var partial = result.Excel == TargetStatus.Written || result.Sheet == TargetStatus.Written;
        Heading = result.Outcome switch
        {
            SubmitOutcome.Success => "Đã gửi báo cáo",
            _ when partial => "Đã ghi một phần",
            _ => "Chưa gửi được báo cáo",
        };
        Summary = partial
            ? $"Excel: {StatusText(result.Excel)} / Sheet: {StatusText(result.Sheet)}"
            : "Không có nơi nào bị ghi. Sửa các lỗi dưới đây rồi bấm \"Thử lại\", hoặc Copy nội dung để tự ghi.";
        Groups = BuildGroups(result.Issues);
        RetryText = result.RemainingTargets == SubmitTargets.Sheet ? "Thử lại phần Sheet" : "Thử lại";
        CanExcelOnly = excelOnly is not null && ExcelOnlyPolicy.IsEligible(result);
    }

    public event EventHandler? CloseRequested;

    /// <summary>"Chưa gửi được báo cáo" / "Đã ghi một phần".</summary>
    public string Heading { get; }

    /// <summary>"Không có nơi nào bị ghi…" or e.g. "Excel: ✓ đã ghi / Sheet: ✗ lỗi".</summary>
    public string Summary { get; }

    /// <summary>Issues grouped by target, Google Sheet first.</summary>
    public IReadOnlyList<IssueGroup> Groups { get; }

    /// <summary>"Thử lại" / "Thử lại phần Sheet".</summary>
    public string RetryText { get; }

    /// <summary>Whether "Chỉ ghi Excel" is offered (decision Q2).</summary>
    public bool CanExcelOnly { get; }

    /// <summary>A retry or Excel-only write is running.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RetryCommand), nameof(ExcelOnlyCommand))]
    public partial bool IsBusy { get; private set; }

    // 🔵 Intent: The clipboard text holds both the Sheet text and the hours, so the user can write them by hand.
    [RelayCommand]
    private void Copy() => _clipboard.SetText(_result.ClipboardText);

    private bool CanRun() => !IsBusy;

    // 🔵 Intent: The popup's callback chooses a full submit or the Sheet-only retry from the previous result.
    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task RetryAsync(CancellationToken ct) => RunAsync(_retry, ct);

    private bool CanRunExcelOnly() => CanExcelOnly && !IsBusy;

    // 🔵 Intent: Q2 — offered only while Google is unavailable and Excel passed its pre-check.
    [RelayCommand(CanExecute = nameof(CanRunExcelOnly))]
    private Task ExcelOnlyAsync(CancellationToken ct) => _excelOnly is null ? Task.CompletedTask : RunAsync(_excelOnly, ct);

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    private async Task RunAsync(Func<CancellationToken, Task> action, CancellationToken ct)
    {
        IsBusy = true;
        try
        {
            await action(ct).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string StatusText(TargetStatus status) => status switch
    {
        TargetStatus.Written => "✓ đã ghi",
        TargetStatus.Failed => "✗ lỗi",
        TargetStatus.Skipped => "— không cần ghi",
        _ => "— chưa ghi",
    };

    private static List<IssueGroup> BuildGroups(IReadOnlyList<PrecheckIssue> issues)
    {
        var groups = new List<IssueGroup>(2);
        AddGroup(groups, "Google Sheet", issues, IssueTarget.Sheet);
        AddGroup(groups, "Excel", issues, IssueTarget.Excel);
        return groups;
    }

    private static void AddGroup(List<IssueGroup> groups, string header, IReadOnlyList<PrecheckIssue> issues, IssueTarget target)
    {
        List<string> lines = [.. issues.Where(i => i.Target == target).Select(i => i.Message)];
        if (lines.Count > 0)
        {
            groups.Add(new IssueGroup(header, lines));
        }
    }
}
