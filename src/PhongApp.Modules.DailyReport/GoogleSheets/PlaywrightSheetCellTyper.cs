using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace PhongApp.Modules.DailyReport.GoogleSheets;

/// <summary>
/// <see cref="ISheetCellTyper"/> with Playwright driving the installed Chrome (or Edge) headless, in a fresh
/// profile: Google sees an anonymous editor, so the sheet must be shared as "anyone with the link can edit".
/// </summary>
public sealed partial class PlaywrightSheetCellTyper(ILogger<PlaywrightSheetCellTyper> logger) : ISheetCellTyper
{
    private const float LoadTimeoutMs = 45_000;
    private const float StepTimeoutMs = 10_000;
    private static readonly string[] _channels = ["chrome", "msedge"];

    // 🔵 Intent: Playwright spike — Name Box selects the cell, Enter opens the in-cell editor, Alt+Enter is a line
    //    break inside the cell, Enter commits. hl=en keeps the UI texts used below stable.
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Browser automation failures become SheetsApiException so the submit flow reports them instead of crashing.")]
    public async Task<bool> TypeIntoEmptyCellAsync(string spreadsheetId, string gid, string cellA1, string text, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spreadsheetId);
        ArgumentException.ThrowIfNullOrWhiteSpace(gid);
        ArgumentException.ThrowIfNullOrWhiteSpace(cellA1);
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            using var playwright = await Playwright.CreateAsync();
            await using var browser = await LaunchAsync(playwright);
            await using var context = await browser.NewContextAsync(new() { Locale = "en-US", ViewportSize = new() { Width = 1400, Height = 900 } });
            var page = await context.NewPageAsync();
            page.SetDefaultTimeout(StepTimeoutMs);

            var id = Uri.EscapeDataString(spreadsheetId);
            var tab = Uri.EscapeDataString(gid);
            await page.GotoAsync(
                $"https://docs.google.com/spreadsheets/d/{id}/edit?hl=en&gid={tab}#gid={tab}",
                new() { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = LoadTimeoutMs });
            ct.ThrowIfCancellationRequested();
            if (!string.Equals(new Uri(page.Url).Host, "docs.google.com", StringComparison.OrdinalIgnoreCase))
            {
                throw new SheetsApiException(SheetsApiErrorKind.Forbidden, "Redirected away from the sheet (not shared publicly).");
            }

            var nameBox = page.Locator("#t-name-box");
            await nameBox.WaitForAsync(new() { Timeout = LoadTimeoutMs });
            await SelectCellAsync(page, nameBox, cellA1);
            ct.ThrowIfCancellationRequested();

            var current = await page.Locator("#t-formula-bar-input").InnerTextAsync();
            if (!string.IsNullOrWhiteSpace(current))
            {
                LogCellNotEmpty(logger, cellA1);
                return false;
            }

            await page.Keyboard.PressAsync("Enter");
            var editor = page.Locator("#waffle-rich-text-editor");
            try
            {
                await editor.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = 5_000 });
            }
            catch (TimeoutException ex)
            {
                throw new SheetsApiException(SheetsApiErrorKind.Forbidden, "The cell editor did not open: the sheet is view-only for anonymous users.", ex);
            }

            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    await page.Keyboard.PressAsync("Alt+Enter");
                }

                if (lines[i].Length > 0)
                {
                    await page.Keyboard.InsertTextAsync(lines[i]);
                }
            }

            await page.Keyboard.PressAsync("Enter");
            await WaitUntilSavedAsync(page);
            LogTyped(logger, cellA1);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (SheetsApiException)
        {
            throw;
        }
        catch (TimeoutException ex)
        {
            throw new SheetsApiException(SheetsApiErrorKind.Network, "Google Sheets did not load or respond in time.", ex);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new SheetsApiException(SheetsApiErrorKind.Unknown, "Browser automation failed: " + ex.Message, ex);
        }
    }

    // 🟡 Intent: Chrome first (user's default browser), then Edge, which every Windows 10/11 has.
    private async Task<IBrowser> LaunchAsync(IPlaywright playwright)
    {
        PlaywrightException? last = null;
        foreach (var channel in _channels)
        {
            try
            {
                return await playwright.Chromium.LaunchAsync(new() { Channel = channel, Headless = true });
            }
            catch (PlaywrightException ex)
            {
                LogChannelUnavailable(logger, channel, ex);
                last = ex;
            }
        }

        throw new SheetsApiException(SheetsApiErrorKind.BrowserUnavailable, "Neither Google Chrome nor Microsoft Edge could be started.", last);
    }

    private static async Task SelectCellAsync(IPage page, ILocator nameBox, string cellA1)
    {
        await nameBox.ClickAsync();
        await nameBox.FillAsync(cellA1);
        await nameBox.PressAsync("Enter");
        for (var i = 0; i < 20; i++)
        {
            await page.WaitForTimeoutAsync(250);
            if (string.Equals((await nameBox.InputValueAsync()).Trim(), cellA1, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        throw new SheetsApiException(SheetsApiErrorKind.Unknown, $"Could not select cell {cellA1} in the browser.");
    }

    // 🟡 Intent: The header shows "Saving…" until the edit reaches Google; the caller confirms through the CSV anyway.
    private static async Task WaitUntilSavedAsync(IPage page)
    {
        var header = page.Locator("#docs-header").First;
        await page.WaitForTimeoutAsync(1_500);
        for (var i = 0; i < 30; i++)
        {
            var text = await header.InnerTextAsync();
            if (!text.Contains("Saving", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            await page.WaitForTimeoutAsync(500);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Google Sheet cell {CellAddress} typed in the browser")]
    private static partial void LogTyped(ILogger logger, string cellAddress);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google Sheet cell {CellAddress} was not empty in the browser; nothing typed")]
    private static partial void LogCellNotEmpty(ILogger logger, string cellAddress);

    [LoggerMessage(Level = LogLevel.Information, Message = "Browser channel {Channel} could not be started")]
    private static partial void LogChannelUnavailable(ILogger logger, string channel, Exception exception);
}
