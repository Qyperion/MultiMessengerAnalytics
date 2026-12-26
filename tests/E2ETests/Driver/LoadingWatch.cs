using Microsoft.Playwright;

using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>What a chat's or channel's loading page showed while it loaded: each figure its progress bar reached, each
/// stage it named and whether it ever said the load failed. Watched from the page itself, so a figure shown for a moment
/// between two reads of a test is not missed; the watch lasts while the page's document does, so the chat is opened by a
/// click, not by its address.</summary>
public static class LoadingWatch
{
    private const string StartScript = """
        () => {
            const seen = { percents: [], stages: [], failed: false };
            window.__loading = seen;
            const add = (list, value) => { if (value && list[list.length - 1] !== value) list.push(value); };
            const read = () => {
                const section = document.querySelector('.loading-section');
                if (!section) return;
                const percent = section.querySelector('.ant-progress-text');
                add(seen.percents, percent ? (percent.getAttribute('title') || percent.textContent || '').trim() : '');
                add(seen.stages, (section.querySelector('h3')?.textContent || '').trim());
                if (section.querySelector('button.ant-btn-primary')?.textContent.includes('Try again')) seen.failed = true;
            };
            new MutationObserver(read).observe(document, { subtree: true, childList: true, characterData: true, attributes: true });
        }
        """;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static Task StartAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.EvaluateAsync(StartScript);
    }

    public static async Task<LoadingSeen> SeenAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        var seen = (await page.EvaluateAsync<JsonElement>("() => window.__loading")).Deserialize<SeenOnPage>(Json)
                   ?? throw new InvalidOperationException("The loading page was not watched.");
        return new LoadingSeen(
            [.. seen.Percents.Select(text => int.TryParse(text.TrimEnd('%'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var percent) ? percent : -1)
                .Where(percent => percent >= 0)],
            seen.Stages,
            seen.Failed);
    }

    private sealed record SeenOnPage(IReadOnlyList<string> Percents, IReadOnlyList<string> Stages, bool Failed);
}

/// <param name="Percents">Each figure of the progress bar in the order shown, a figure repeated only after another.</param>
/// <param name="Stages">Each heading of the stage in the order shown.</param>
/// <param name="Failed">Whether the page ever offered to try the load again.</param>
public sealed record LoadingSeen(IReadOnlyList<int> Percents, IReadOnlyList<string> Stages, bool Failed)
{
    /// <summary>The figures between the empty bar and the full one: the progress the load showed on its way.</summary>
    public IReadOnlyList<int> OnTheWay => [.. Percents.Where(percent => percent is > 0 and < 100)];
}
