using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Invariants;

using System.Text.Json;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>The tabs of a statistics page as the page shows them: the strip of top tabs and, under a tab that groups
/// others, the strip of its sub-tabs. In the simple view, and on a page without groups, there is no second strip.</summary>
public static class StatTree
{
    public const int Top = 0;
    public const int Sub = 1;

    // A chat's statistics are computed when its page opens, before the tabs show.
    private const float ShowTimeoutMilliseconds = 60_000;
    private const float OpenTimeoutMilliseconds = 15_000;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static async Task<TreeState> ReadAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return (await page.EvaluateAsync<JsonElement>("() => window.__e2e.tree()")).Deserialize<TreeState>(Json)
               ?? throw new InvalidOperationException("The page described no tabs.");
    }

    public static Task WaitUntilShownAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.WaitForFunctionAsync(
            "() => !!window.__e2e && window.__e2e.tree().top.length > 0",
            null,
            new PageWaitForFunctionOptions { Timeout = ShowTimeoutMilliseconds });
    }

    /// <summary>Opens the top tab of this title and, when given, the sub-tab of that title under it.</summary>
    public static async Task OpenPathAsync(IPage page, string top, string? sub = null)
    {
        await WaitUntilShownAsync(page);
        await OpenAsync(page, Top, IndexOf((await ReadAsync(page)).Top, top), top);
        if (sub is not null)
            await OpenAsync(page, Sub, IndexOf((await ReadAsync(page)).Sub ?? [], sub), sub);
    }

    private static int IndexOf(IReadOnlyList<TreeTab> strip, string title)
    {
        for (var index = 0; index < strip.Count; index++)
        {
            if (strip[index].Text == title)
                return index;
        }

        throw new InvalidOperationException($"The page has no tab “{title}”: it shows {string.Join(", ", strip.Select(tab => tab.Text))}.");
    }

    /// <summary>Waits until the page shows the tab of this title open, whatever opened it.</summary>
    /// <param name="level"><see cref="Top"/> or <see cref="Sub"/>.</param>
    public static Task WaitUntilOpenAsync(IPage page, string title, int level = Top)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.WaitForFunctionAsync(
            """
            ([level, title]) => {
                const tree = window.__e2e.tree();
                const strip = level === 0 ? tree.top : tree.sub;
                return !!strip && strip.some(tab => tab.active && tab.text === title);
            }
            """,
            new object[] { level, title },
            new PageWaitForFunctionOptions { Timeout = OpenTimeoutMilliseconds });
    }

    /// <summary>Clicks the tab and waits until the page shows it open.</summary>
    /// <param name="level"><see cref="Top"/> or <see cref="Sub"/>.</param>
    public static async Task OpenAsync(IPage page, int level, int index, string title)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (!await page.EvaluateAsync<bool>("([level, index]) => window.__e2e.clickTree(level, index)", new object[] { level, index }))
            throw new InvalidOperationException($"The page has no tab “{title}” at {index} of strip {level}.");

        try
        {
            await WaitUntilOpenAsync(page, title, level);
        }
        catch (TimeoutException)
        {
            throw new PageStoppedAnsweringException($"the tab “{title}” did not open within {OpenTimeoutMilliseconds / 1000:0} s of its click");
        }
    }
}

public sealed record TreeTab(string Text, bool Active);

/// <param name="Sub">Null where the open tab groups no others.</param>
public sealed record TreeState(IReadOnlyList<TreeTab> Top, IReadOnlyList<TreeTab>? Sub)
{
    /// <summary>The titles of the open tab and of its open sub-tab.</summary>
    public IReadOnlyList<string> OpenPath =>
    [
        .. Top.Where(tab => tab.Active).Select(tab => tab.Text).Take(1),
        .. (Sub ?? []).Where(tab => tab.Active).Select(tab => tab.Text).Take(1),
    ];
}
