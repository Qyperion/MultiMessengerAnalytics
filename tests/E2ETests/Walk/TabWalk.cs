using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Invariants;

namespace MultiMessengerAnalytics.E2ETests.Walk;

/// <summary>A tab the walk opened and the address the page gave it.</summary>
public sealed record WalkedTab(IReadOnlyList<string> Path, string Address)
{
    public string Name => string.Join(" › ", Path);

    /// <summary>Whether this is the tab of <paramref name="path"/>, written as <see cref="Name"/> writes it, or a sub-tab
    /// under it.</summary>
    public bool IsUnder(string path) => Name == path || Name.StartsWith(path + " › ", StringComparison.Ordinal);
}

/// <summary>Walks a statistics page through every tab its strips show — the tabs come from the page, so a new tab joins
/// the walk without a change here — and holds each to the invariants.</summary>
public sealed class TabWalk(IPage page, PageCheck check)
{
    public string Where { get; private set; } = string.Empty;

    /// <summary>Opens every tab and sub-tab in turn from the page open now.</summary>
    /// <param name="withSwitches">Also turns each switch inside each tab through its options.</param>
    public async Task<IReadOnlyList<WalkedTab>> EveryTabAsync(string subject, bool withSwitches)
    {
        Where = subject;
        await StatTree.WaitUntilShownAsync(page);
        var walked = new List<WalkedTab>();
        var top = (await StatTree.ReadAsync(page)).Top;
        for (var topIndex = 0; topIndex < top.Count; topIndex++)
        {
            Where = $"{subject} › {top[topIndex].Text}";
            await StatTree.OpenAsync(page, StatTree.Top, topIndex, top[topIndex].Text);
            if ((await StatTree.ReadAsync(page)).Sub is not { } sub)
            {
                walked.Add(await TabAsync(subject, [top[topIndex].Text], withSwitches));
                continue;
            }

            for (var subIndex = 0; subIndex < sub.Count; subIndex++)
            {
                Where = $"{subject} › {top[topIndex].Text} › {sub[subIndex].Text}";
                await StatTree.OpenAsync(page, StatTree.Sub, subIndex, sub[subIndex].Text);
                walked.Add(await TabAsync(subject, [top[topIndex].Text, sub[subIndex].Text], withSwitches));
            }
        }

        // The page still answers after the walk: the first tab opens again.
        Where = $"{subject} › back to {top[0].Text}";
        await StatTree.OpenAsync(page, StatTree.Top, 0, top[0].Text);
        return walked;
    }

    /// <summary>Opens each tab by its address in a fresh page load: the tab the address names opens, not the first.</summary>
    public async Task ByAddressAsync(string subject, IReadOnlyList<WalkedTab> tabs)
    {
        ArgumentNullException.ThrowIfNull(tabs);

        foreach (var tab in tabs)
        {
            Where = $"{subject} › {tab.Name} › by address";
            await BlazorCircuit.OpenAsync(page, tab.Address);
            await StatTree.WaitUntilShownAsync(page);
            var opened = (await StatTree.ReadAsync(page)).OpenPath;
            if (!opened.SequenceEqual(tab.Path))
                check.Record(new Violation(Invariant.Address, Where, $"{tab.Address} opened “{string.Join(" › ", opened)}”"));

            await check.CheckAsync(Where);
        }
    }

    private async Task<WalkedTab> TabAsync(string subject, IReadOnlyList<string> path, bool withSwitches)
    {
        var tab = new WalkedTab(path, string.Empty);
        Where = $"{subject} › {tab.Name}";
        await check.CheckAsync(Where);
        if (withSwitches)
            await InTabSwitches.EveryPositionAsync(page, check, Where);

        return tab with { Address = new Uri(page.Url).PathAndQuery };
    }
}
