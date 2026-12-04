using System.Globalization;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using BatchGetRequest = Google.Apis.Sheets.v4.SpreadsheetsResource.ValuesResource.BatchGetRequest;
using GetRequest = Google.Apis.Sheets.v4.SpreadsheetsResource.ValuesResource.GetRequest;
using UpdateRequest = Google.Apis.Sheets.v4.SpreadsheetsResource.ValuesResource.UpdateRequest;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary><see cref="ISheetsApiClient"/> over <see cref="SheetsService"/>; a fresh authorized service per call.</summary>
public sealed class SheetsApiClient(IGoogleAuthService auth) : ISheetsApiClient
{
    // 🔵 Intent: Only the tab titles are requested (fields mask), used to find the month tab.
    public Task<IReadOnlyList<string>> GetSheetTitlesAsync(string spreadsheetId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spreadsheetId);
        return CallAsync<IReadOnlyList<string>>(
            async service =>
            {
                var request = service.Spreadsheets.Get(spreadsheetId);
                request.Fields = "sheets.properties.title";
                var spreadsheet = await request.ExecuteAsync(ct);
                return [.. (spreadsheet.Sheets ?? []).Select(s => s.Properties?.Title ?? "")];
            },
            ct);
    }

    // 🔵 Intent: One round trip for the header row and the name column (FORMATTED_VALUE, as the user sees them).
    public Task<IReadOnlyList<SheetValues>> BatchGetFormattedAsync(string spreadsheetId, IReadOnlyList<string> rangesA1, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spreadsheetId);
        ArgumentNullException.ThrowIfNull(rangesA1);
        return CallAsync<IReadOnlyList<SheetValues>>(
            async service =>
            {
                var request = service.Spreadsheets.Values.BatchGet(spreadsheetId);
                request.Ranges = rangesA1.ToList();
                request.ValueRenderOption = BatchGetRequest.ValueRenderOptionEnum.FORMATTEDVALUE;
                request.MajorDimension = BatchGetRequest.MajorDimensionEnum.ROWS;
                var response = await request.ExecuteAsync(ct);
                return [.. (response.ValueRanges ?? []).Select(ToSheetValues)];
            },
            ct);
    }

    // 🔵 Intent: Re-check of the target cell just before writing; an empty cell comes back without values (null).
    public Task<string?> GetCellAsync(string spreadsheetId, string rangeA1, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spreadsheetId);
        ArgumentException.ThrowIfNullOrWhiteSpace(rangeA1);
        return CallAsync(
            async service =>
            {
                var request = service.Spreadsheets.Values.Get(spreadsheetId, rangeA1);
                request.ValueRenderOption = GetRequest.ValueRenderOptionEnum.FORMATTEDVALUE;
                var rows = ToSheetValues(await request.ExecuteAsync(ct)).Rows;
                return rows.Count > 0 && rows[0].Count > 0 ? rows[0][0] : null;
            },
            ct);
    }

    // 🔵 Intent: RAW so the report text is stored verbatim (a leading "=" or "#123" is never interpreted).
    public Task UpdateCellRawAsync(string spreadsheetId, string rangeA1, string text, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spreadsheetId);
        ArgumentException.ThrowIfNullOrWhiteSpace(rangeA1);
        ArgumentNullException.ThrowIfNull(text);
        return CallAsync(
            async service =>
            {
                var body = new ValueRange { Values = [[text]] };
                var request = service.Spreadsheets.Values.Update(body, spreadsheetId, rangeA1);
                request.ValueInputOption = UpdateRequest.ValueInputOptionEnum.RAW;
                await request.ExecuteAsync(ct);
                return true;
            },
            ct);
    }

    // 🟡 Intent: Testable conversion: missing rows/cells become empty, numbers and booleans become invariant text.
    internal static SheetValues ToSheetValues(ValueRange range)
    {
        ArgumentNullException.ThrowIfNull(range);
        IReadOnlyList<IReadOnlyList<string>> rows =
        [
            .. (range.Values ?? []).Select(row =>
                (IReadOnlyList<string>)[.. (row ?? []).Select(cell => Convert.ToString(cell, CultureInfo.InvariantCulture) ?? "")]),
        ];
        return new SheetValues(range.Range ?? "", rows);
    }

    // 🔵 Intent: Task notes — every call maps failures to SheetsApiException; the caller's own cancellation is
    //    rethrown as is. Nothing (cell contents, spreadsheet ID) is logged here.
    private async Task<T> CallAsync<T>(Func<SheetsService, Task<T>> action, CancellationToken ct)
    {
        try
        {
            using var service = await auth.CreateSheetsServiceAsync(ct);
            return await action(service);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw SheetsErrorMapper.Map(ex);
        }
    }
}
