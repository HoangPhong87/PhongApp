namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>A tab of a public spreadsheet: its title and its gid (the id used in URLs and CSV export).</summary>
public sealed record PublicSheetTab(string Title, string Gid);
