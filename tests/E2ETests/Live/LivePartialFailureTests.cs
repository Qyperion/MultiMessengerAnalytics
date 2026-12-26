using Microsoft.Playwright;

using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.TestData.Generation;

using System.Text.RegularExpressions;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>A failure that leaves the rest standing: a chat a Global run cannot read, and the calls statistics do not
/// depend on. On a host of its own, as the host logs both.</summary>
public partial class LivePartialFailureTests(OwnSyntheticHostPage app) : E2ETest(app), IClassFixture<OwnSyntheticHostPage>
{
    /// <summary>A picture the messenger sent, not the drawing the app makes from a name where it has none.</summary>
    private const string Picture = "img[src^=\"data:image/\"]:not([src^=\"data:image/svg\"])";

    // Every chat of the world is read and summarized in the run.
    private const float RunTimeoutMilliseconds = 180_000;

    [E2EFact]
    public async Task AGlobalRunWithAChatThatFails_Ends_NamesTheChat_AndOpensTheStatisticsOfTheRest()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, SyntheticScenarios.ChatFailsAlways);
        var failing = LiveChats.WithPartner(SyntheticScenarios.FailingChatPartner.FirstName);
        await BlazorCircuit.OpenAsync(Page, GlobalRun.Loading);
        var start = Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Start summarizing" });
        await Expect(start).ToBeEnabledAsync();

        // Act
        await start.ClickAsync();
        await Expect(Page.GetByText("Global summary finished", new PageGetByTextOptions { Exact = true }))
            .ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = RunTimeoutMilliseconds });
        await Page.Locator(".ant-collapse-header").Filter(new LocatorFilterOptions { HasText = "could not be summarized" }).ClickAsync();

        // Assert
        await Expect(Page.Locator(".global-run-failure-name")).ToHaveTextAsync([failing.Name]);
        await Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Open statistics" }).ClickAsync();
        await Page.WaitForURLAsync(url => new Uri(url).AbsolutePath == GlobalRun.Statistics);
        await StatTree.WaitUntilShownAsync(Page);
    }

    [E2EFact]
    public async Task CallsTheStatisticsDoNotNeedThatFail_LeaveTheStatistics_WithoutPhotosOrReactors_AndOnlyWarnings()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, SyntheticScenarios.OptionalFails);
        var logFrom = Host.OutputCount;
        await SettingsPage.SetSwitchAsync(Page, SettingsPage.FindWhoReacted, on: true);

        // Act
        await LiveChats.OpenStatisticsAsync(Page, LiveChats.Named(WorldGenerator.SmallGroupName));
        await StatTree.OpenPathAsync(Page, "Interactions");
        var interactions = (await StatTree.ReadAsync(Page)).Sub ?? [];
        await BlazorCircuit.OpenAsync(Page, "/groups");
        await Expect(Page.Locator("tr.ant-table-row").First).ToBeVisibleAsync();
        var groupPhotos = await Page.Locator($"tr.ant-table-row .ant-avatar {Picture}").CountAsync();
        var log = Host.OutputFrom(logFrom);

        // Assert
        Assert.DoesNotContain(interactions, tab => tab.Text == "Reactions");
        Assert.Equal(0, groupPhotos);
        Assert.Contains(log, line => Level(line) == "WRN" && line.Contains(" failed; ", StringComparison.Ordinal));
        Assert.DoesNotContain(log, line => Level(line) is "ERR" or "FTL");
    }

    private static string? Level(string line) => LogRecord().Match(line) is { Success: true } record ? record.Groups["level"].Value : null;

    [GeneratedRegex(@"^\[\d{4}-\d{2}-\d{2} [\d:.]+ (?<level>[A-Z]{3})\]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LogRecord();
}
