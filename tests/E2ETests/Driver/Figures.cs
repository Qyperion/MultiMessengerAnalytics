using Microsoft.Playwright;

using System.Text.Json;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>The figures a page shows, read as a person reads them: a score card by its title, a table's cell by the name
/// of its row and the title of its column. Only what is shown counts, so the panes of tabs opened before are passed
/// over. Texts come with runs of spaces and line breaks made one space and without the joiners that keep a hint with
/// its title; a no-break space, which a regional format may write between digits, stays.</summary>
public static class Figures
{
    private const float ReadTimeoutMilliseconds = 15_000;

    private const string Helpers = """
        const shown = el => !!el && el.getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden';
        const norm = text => (text || '').replace(/⁠/g, '').replace(/[ \t\r\n]+/g, ' ').trim();
        const withoutAction = el => {
            const copy = el.cloneNode(true);
            copy.querySelectorAll('.kpi-card__action').forEach(action => action.remove());
            return norm(copy.textContent);
        };
        const scopes = card => card === null
            ? [document]
            : [...document.querySelectorAll('.ant-card')].filter(el => shown(el)
                && [...el.querySelectorAll(':scope > .ant-card-head .ant-card-head-title')].some(head => norm(head.textContent) === card));
        const tablesIn = scope => [
            ...[...scope.querySelectorAll('.ant-table')].map(table => ({
                headers: [...table.querySelectorAll('.ant-table-thead th')],
                rows: [...table.querySelectorAll('.ant-table-tbody tr')].filter(row => !row.classList.contains('ant-table-measure-row')),
            })),
            ...[...scope.querySelectorAll('table')].filter(table => !table.closest('.ant-table')).map(table => ({
                headers: [...table.querySelectorAll('thead th')],
                rows: [...table.querySelectorAll('tbody tr')],
            })),
        ].filter(table => table.rows.some(shown));
        """;

    private const string KpiScript = $$"""
        ([title]) => {
            {{Helpers}}
            const card = [...document.querySelectorAll('.kpi-card')].find(el => shown(el)
                && withoutAction(el.querySelector('.ant-statistic-title') || el) === title);
            if (!card) return null;
            const part = selector => { const el = card.querySelector(selector); return el ? norm(el.textContent) : null; };
            return { figure: part('.kpi-card__figure'), caption: part('.kpi-card__caption'), quote: part('.kpi-card__quote') };
        }
        """;

    private const string CellScript = $$"""
        ([row, column, card]) => {
            {{Helpers}}
            for (const scope of scopes(card)) {
                for (const table of tablesIn(scope)) {
                    const index = table.headers.map(header => norm(header.textContent)).indexOf(column);
                    if (index < 0) continue;
                    const found = table.rows.find(tr => [...tr.children].some(cell => norm(cell.textContent) === row));
                    if (found && found.children[index]) return norm(found.children[index].textContent);
                }
            }
            return null;
        }
        """;

    private const string ColumnScript = $$"""
        ([column, card]) => {
            {{Helpers}}
            for (const scope of scopes(card)) {
                for (const table of tablesIn(scope)) {
                    const index = table.headers.map(header => norm(header.textContent)).indexOf(column);
                    if (index >= 0) return table.rows.map(tr => tr.children[index] ? norm(tr.children[index].textContent) : '');
                }
            }
            return null;
        }
        """;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>The score card of this title, once the page shows it.</summary>
    public static async Task<KpiReading> KpiAsync(IPage page, string title) =>
        (await ReadAsync(page, KpiScript, [title], $"a score card “{title}”")).Deserialize<KpiReading>(Json)
        ?? throw new InvalidOperationException($"The score card “{title}” read as nothing.");

    /// <summary>Whether the page shows a score card of this title now, without waiting for one.</summary>
    public static async Task<bool> HasKpiAsync(IPage page, string title)
    {
        ArgumentNullException.ThrowIfNull(page);

        return (await page.EvaluateAsync<JsonElement>(KpiScript, new object[] { title })).ValueKind != JsonValueKind.Null;
    }

    /// <summary>The cell of the row that holds a cell <paramref name="row"/>, under the column titled
    /// <paramref name="column"/>, in the first shown table that has both.</summary>
    /// <param name="card">The title of the card the table stands in, where several tables share a column's title.</param>
    public static async Task<string> CellAsync(IPage page, string row, string column, string? card = null) =>
        (await ReadAsync(page, CellScript, [row, column, card], $"a cell “{row}” × “{column}”{In(card)}")).GetString() ?? string.Empty;

    /// <summary>The column titled so, top to bottom, of the first shown table that has it.</summary>
    public static async Task<IReadOnlyList<string>> ColumnAsync(IPage page, string column, string? card = null) =>
        (await ReadAsync(page, ColumnScript, [column, card], $"a column “{column}”{In(card)}")).Deserialize<List<string>>(Json) ?? [];

    private static string In(string? card) => card is null ? string.Empty : $" in the card “{card}”";

    private static async Task<JsonElement> ReadAsync(IPage page, string script, object?[] arguments, string what)
    {
        ArgumentNullException.ThrowIfNull(page);

        try
        {
            var handle = await page.WaitForFunctionAsync(script, arguments, new PageWaitForFunctionOptions { Timeout = ReadTimeoutMilliseconds });
            return await handle.JsonValueAsync<JsonElement>();
        }
        catch (TimeoutException exception)
        {
            throw new InvalidOperationException($"The page showed no {what} within {ReadTimeoutMilliseconds / 1000:0} s.", exception);
        }
    }
}

/// <param name="Caption">The line under the figure; null where the card has none.</param>
/// <param name="Quote">The message the card quotes; null where it quotes none.</param>
public sealed record KpiReading(string Figure, string? Caption, string? Quote);
