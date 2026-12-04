using CommunityToolkit.Mvvm.ComponentModel;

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

    [ObservableProperty]
    public partial string? TicketError { get; set; }

    [ObservableProperty]
    public partial string? HoursError { get; set; }

    /// <summary>True while nothing has been typed in the row.</summary>
    public bool IsBlank => string.IsNullOrWhiteSpace(Ticket) && string.IsNullOrWhiteSpace(HoursText);
}
