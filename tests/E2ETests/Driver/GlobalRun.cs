using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Invariants;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>Global statistics: the chats picked, a run that summarizes them, then the statistics of a scope.</summary>
public static class GlobalRun
{
    public const string Loading = "/global/loading";
    public const string Statistics = "/global/statistics";

    // Every chat of the world is read and summarized in the run.
    private const float RunTimeoutMilliseconds = 180_000;

    /// <summary>Starts a run of the chats the picker offers by default, holds the picker and the finished run to the
    /// invariants, and opens the statistics the run made.</summary>
    public static async Task RunAsync(IPage page, PageCheck check)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(check);

        await BlazorCircuit.OpenAsync(page, Loading);
        var start = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Start summarizing" });
        await Expect(start).ToBeEnabledAsync();
        await check.CheckAsync("Global › the chats to summarize");

        await start.ClickAsync();
        var openStatistics = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Open statistics" });
        await Expect(openStatistics.Or(page.Locator(".full-width-flex-tabs")))
            .ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = RunTimeoutMilliseconds });
        if (await openStatistics.IsVisibleAsync())
        {
            // The finished run opens the statistics by itself after a countdown, which is stopped to look at the run.
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Stay here" }).ClickAsync();
            await check.CheckAsync("Global › the finished run");
            await openStatistics.ClickAsync();
        }

        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == Statistics);
        await StatTree.WaitUntilShownAsync(page);
    }

    /// <summary>Opens the statistics of the scope, after a run of its own when the session has none yet.</summary>
    /// <param name="scope">private or groups, as the address names it.</param>
    public static async Task OpenAsync(IPage page, PageCheck check, string scope)
    {
        ArgumentNullException.ThrowIfNull(page);

        await BlazorCircuit.OpenAsync(page, $"{Statistics}?scope={scope}");
        var firstRun = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Choose chats" });
        await Expect(firstRun.Or(page.Locator(".full-width-flex-tabs"))).ToBeVisibleAsync();
        if (await firstRun.IsVisibleAsync())
        {
            await RunAsync(page, check);
            await BlazorCircuit.OpenAsync(page, $"{Statistics}?scope={scope}");
        }

        await StatTree.WaitUntilShownAsync(page);
    }
}
