using CommunityToolkit.Mvvm.ComponentModel;
using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>One editable row of the report popup.</summary>
public sealed partial class ReportEntryRowViewModel : ObservableObject
{
    public ReportEntryRowViewModel()
    {
        Ticket = "";
        HoursText = "";
    }

    [ObservableProperty]
    public partial string Ticket { get; set; }

    [ObservableProperty]
    public partial string HoursText { get; set; }

    /// <summary>Task (を対応します。) or 調査 (を調査します。); Task by default.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTask), nameof(IsResearch))]
    public partial WorkAction Action { get; set; }

    [ObservableProperty]
    public partial string? TicketError { get; set; }

    [ObservableProperty]
    public partial string? HoursError { get; set; }

    /// <summary>Radio button "Task".</summary>
    public bool IsTask
    {
        get => Action == WorkAction.Task;
        set
        {
            if (value)
            {
                Action = WorkAction.Task;
            }
        }
    }

    /// <summary>Radio button "調査".</summary>
    public bool IsResearch
    {
        get => Action == WorkAction.Research;
        set
        {
            if (value)
            {
                Action = WorkAction.Research;
            }
        }
    }

    /// <summary>True while nothing has been typed in the row.</summary>
    public bool IsBlank => string.IsNullOrWhiteSpace(Ticket) && string.IsNullOrWhiteSpace(HoursText);
}
