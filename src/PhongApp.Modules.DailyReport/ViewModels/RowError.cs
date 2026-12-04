namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Inline errors of the row at <paramref name="Index"/>; null means the field is valid.</summary>
public sealed record RowError(int Index, string? TicketError, string? HoursError);
