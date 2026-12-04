namespace PhongApp.Modules.DailyReport.Excel;

/// <summary>
/// Rows added for new tickets, the total row after the insert, and the addresses of total-row formulas that are
/// not a simple SUM and were left unchanged (the user should check them).
/// </summary>
public sealed record RowInsertResult(IReadOnlyList<int> NewRowNumbers, int NewTotalRow, IReadOnlyList<string> Warnings);
