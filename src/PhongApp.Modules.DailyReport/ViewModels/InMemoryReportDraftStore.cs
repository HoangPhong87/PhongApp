namespace PhongApp.Modules.DailyReport.ViewModels;

/// <summary>Single-slot in-memory draft store, registered as a singleton.</summary>
public sealed class InMemoryReportDraftStore : IReportDraftStore
{
    private readonly Lock _gate = new();
    private ReportDraft? _draft;

    // 🟡 Intent: Only the latest draft is kept; a draft for another day is ignored (CA1716: Get → Find, date → day).
    public ReportDraft? Find(DateOnly day)
    {
        lock (_gate)
        {
            return _draft?.Date == day ? _draft : null;
        }
    }

    public void Save(ReportDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        lock (_gate)
        {
            _draft = draft;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _draft = null;
        }
    }
}
