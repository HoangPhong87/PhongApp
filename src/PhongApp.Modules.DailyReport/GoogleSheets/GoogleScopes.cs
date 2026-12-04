using Google.Apis.Sheets.v4;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>OAuth scopes requested at sign-in (decision Q1: Sheets plus the email for display).</summary>
public static class GoogleScopes
{
    public static IReadOnlyList<string> All { get; } = [SheetsService.Scope.Spreadsheets, "openid", "email"];
}
