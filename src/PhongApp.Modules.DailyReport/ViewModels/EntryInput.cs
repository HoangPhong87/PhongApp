using PhongApp.Modules.DailyReport.Models;

namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>One popup row as typed by the user (not yet validated).</summary>
public sealed record EntryInput(string Ticket, string HoursText, WorkAction Action = WorkAction.Task);
