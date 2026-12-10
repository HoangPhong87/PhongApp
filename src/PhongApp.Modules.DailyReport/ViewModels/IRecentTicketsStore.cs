namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Remembers the tickets of the last written report so the next popup starts with them.</summary>
public interface IRecentTicketsStore
{
    /// <summary>The remembered tickets; empty when there are none or the file cannot be read.</summary>
    IReadOnlyList<RecentTicket> Load();

    /// <summary>Replaces the remembered tickets; failures are logged, never thrown.</summary>
    void Save(IReadOnlyList<RecentTicket> tickets);
}
