using Microsoft.Playwright;

using System.Text.Json;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>The diagnostics page of the calls the session's messenger answered: the host's whole log, newest first, and
/// a filter by the call's operation.</summary>
public static class ApiLog
{
    public const string Route = "/diagnostics/telegram";

    /// <summary>What the made-up messenger logs for a page of a chat's history.</summary>
    public const string HistoryPage = "GetHistoryPage";

    /// <summary>What it logs for the people who reacted to a message.</summary>
    public const string Reactors = "GetMessageReactors";

    // The table is filtered once all its rows are of the operation and it counts fewer calls than the whole log, whose
    // count stands beside the filter; a filter that matches nothing says so in a sentence of its own. The log always
    // holds more than one operation, from the sign-in on.
    private const string FilteredCountScript = """
        operation => {
            const empty = document.querySelector('.diag-page .ant-empty-description');
            if (empty && empty.textContent.includes('match the filters')) return { count: 0 };
            const rows = [...document.querySelectorAll('.diag-page tr.ant-table-row')];
            if (rows.length === 0 || !rows.every(row => row.cells[1]?.textContent.trim() === operation)) return null;
            const number = text => Number((text || '').replace(/[^\d]/g, ''));
            const total = number(document.querySelector('.diag-filters .ant-tag')?.textContent.match(/[\d,]+/)?.[0]);
            const pager = document.querySelector('.diag-page .ant-pagination-total-text')?.textContent.match(/of ([\d,]+)/);
            const shown = pager ? number(pager[1]) : rows.length;
            return shown < total ? { count: shown } : null;
        }
        """;

    /// <summary>Opens the page and counts the calls of the operation in the whole log.</summary>
    public static async Task<int> CountAsync(IPage page, string operation)
    {
        ArgumentNullException.ThrowIfNull(page);

        await BlazorCircuit.OpenAsync(page, Route);
        var filter = page.GetByPlaceholder("Filter by operation");
        await filter.FillAsync(operation);
        await filter.PressAsync("Enter");
        var counted = await page.WaitForFunctionAsync(FilteredCountScript, operation);
        return (await counted.JsonValueAsync<JsonElement>()).GetProperty("count").GetInt32();
    }
}
