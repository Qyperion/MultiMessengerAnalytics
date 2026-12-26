using Microsoft.Playwright;

using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;
using MultiMessengerAnalytics.E2ETests.Walk;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;

using System.Text.RegularExpressions;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>A chat's and a channel's load from a messenger that answers slowly, asks to wait or breaks off: the loading
/// page shows how far it got and reaches the statistics without a word of failure.</summary>
public partial class LiveLoadingTests(SyntheticHostPage app) : E2ETest(app), IClassFixture<SyntheticHostPage>
{
    private const string StatisticsSegment = "/statistics";

    private static readonly Chat FadedChat = LiveChats.WithPartner(WorldGenerator.FadedPartner.FirstName);

    [E2EFact]
    public async Task ASlowChat_ShowsItsProgressGrow_AndReachesTheStatistics()
    {
        // Act
        var (seen, check) = await LoadAsync(SyntheticScenarios.Slow, "/dialogs", FadedChat);

        // Assert
        check.AssertClean();
        AssertGrewToTheEnd(seen);
    }

    [E2EFact]
    public async Task ASlowChannel_ShowsItsProgressGrow_AndReachesTheStatistics()
    {
        // Act
        var (seen, check) = await LoadAsync(SyntheticScenarios.Slow, "/channels", LiveChats.Named(WalkSubjects.SignedChannel));

        // Assert
        check.AssertClean();
        AssertGrewToTheEnd(seen);
    }

    [E2EFact]
    public async Task AListReloadedWhileItIsOnItsWay_IsCountedInTheReloadedPage()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, SyntheticScenarios.Slow);
        await BlazorCircuit.OpenAsync(Page, "/dialogs");

        // Act
        await BlazorCircuit.OpenAsync(Page, "/dialogs");

        // Assert
        await Expect(ConversationList.RefreshButton(Page)).ToBeEnabledAsync();
        await Expect(ConversationList.Cell(ConversationList.Row(Page, WalkSubjects.RichChat), "Messages")).ToHaveTextAsync(Count());
    }

    [E2EFact]
    public async Task TheChatFinderOnTheLoadingPageOfOneChat_OpensAnother()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, SyntheticScenarios.Slow);
        await BlazorCircuit.OpenAsync(Page, "/dialogs");
        var check = new PageCheck(App, "loading:chat finder", SyntheticConversationProviderInfo.MessengerDisplayName);
        var where = $"/dialogs › {WalkSubjects.RichChat}";

        // Act
        await check.RunAsync(
            async () =>
            {
                await ConversationList.OpenAsync(Page, ConversationList.Row(Page, WalkSubjects.RichChat));
                await Expect(Page.Locator(".loading-section")).ToContainTextAsync(WalkSubjects.RichChat);
                await AppShell.OpenChatFinderAsync(Page);
                await Page.Keyboard.TypeAsync(FadedChat.Name);
                await Page.Locator(".chat-finder__panel .chat-finder__name").Filter(new LocatorFilterOptions { HasText = FadedChat.Name }).ClickAsync();
                where = $"{FadedChat.Name} from the loading page of {WalkSubjects.RichChat}";
                await Page.WaitForURLAsync(url => new Uri(url).AbsolutePath == WalkSubjects.StatisticsRoute(FadedChat));
                await StatTree.WaitUntilShownAsync(Page);
                await check.CheckAsync(where);
            },
            () => where);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task AMessengerThatAsksToWait_IsWaitedFor_WithTheWaitOnThePage_AndTheLoadReachesTheStatistics()
    {
        // Act
        var (seen, check) = await LoadAsync(SyntheticScenarios.Throttled, "/dialogs", FadedChat);

        // Assert
        check.AssertClean();
        Assert.False(seen.Failed, "The page offered to try again.");
        Assert.All(seen.Stages, stage => Assert.DoesNotContain("could not be loaded", stage, StringComparison.Ordinal));
        Assert.Contains(seen.Stages, stage => stage.StartsWith($"{SyntheticConversationProviderInfo.MessengerDisplayName} asked to wait — resuming in ", StringComparison.Ordinal));
    }

    [E2EFact]
    public async Task AConnectionThatBreaksOffTwice_IsNotShownAsAFailure_AndTheLoadReachesTheStatistics()
    {
        // Act
        var (seen, check) = await LoadAsync(SyntheticScenarios.Interrupted, "/dialogs", FadedChat);

        // Assert
        check.AssertClean();
        Assert.False(seen.Failed, "The page offered to try again.");
        Assert.All(seen.Stages, stage => Assert.DoesNotContain("could not be loaded", stage, StringComparison.Ordinal));
    }

    /// <summary>Signs in to the scenario's account, opens the chat from its list and watches its loading page until the
    /// statistics show.</summary>
    private async Task<(LoadingSeen Seen, PageCheck Check)> LoadAsync(SyntheticScenario scenario, string list, Chat chat)
    {
        await LiveSignIn.AsAsync(App, scenario);
        await BlazorCircuit.OpenAsync(Page, list);
        var check = new PageCheck(App, $"loading:{scenario.Name}:{chat.Name}", SyntheticConversationProviderInfo.MessengerDisplayName);
        var where = $"{list} › {chat.Name}";
        LoadingSeen? seen = null;
        await check.RunAsync(
            async () =>
            {
                await LoadingWatch.StartAsync(Page);
                await ConversationList.OpenAsync(Page, ConversationList.Row(Page, chat.Name));
                await Page.WaitForURLAsync(url => url.Contains(StatisticsSegment, StringComparison.Ordinal));
                await StatTree.WaitUntilShownAsync(Page);
                where = $"{chat.Name} › the statistics the load opened";
                await check.CheckAsync(where);
                seen = await LoadingWatch.SeenAsync(Page);
            },
            () => where);
        return (seen ?? new LoadingSeen([], [], Failed: false), check);
    }

    [GeneratedRegex(@"^\s*[\d,]+\s*$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Count();

    private static void AssertGrewToTheEnd(LoadingSeen seen)
    {
        Assert.False(seen.Failed, "The page offered to try again.");
        Assert.NotEmpty(seen.OnTheWay);
        Assert.True(
            seen.Percents.Zip(seen.Percents.Skip(1)).All(pair => pair.First < pair.Second),
            $"The bar did not only grow: {string.Join(", ", seen.Percents)}.");
    }
}
