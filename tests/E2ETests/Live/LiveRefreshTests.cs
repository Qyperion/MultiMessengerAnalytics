using Microsoft.Playwright;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;
using MultiMessengerAnalytics.E2ETests.Walk;
using MultiMessengerAnalytics.TestData.Generation;

using System.Text.RegularExpressions;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>The account whose every list read after the first brings new messages and a new chat, on a host of its own
/// whose log of the messenger's calls is the account's alone. Each refresh moves the account a step on, so each test
/// measures from where it finds the account.</summary>
public partial class LiveRefreshTests(OwnSyntheticHostPage app) : E2ETest(app), IClassFixture<OwnSyntheticHostPage>
{
    private const string PrivateChats = "Private chats";

    private static readonly SyntheticScenario Account = SyntheticScenarios.GrowsOnRefresh;

    /// <summary>What each refresh adds to the chats that grow.</summary>
    private const int NewMessagesPerRefresh = 2;

    [E2EFact]
    public async Task ARefresh_BringsTheNewChatAndTheNewCount_AndTheChatOpenedBefore_ReadsOnlyWhatIsNew()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, Account);
        var chat = WalkSubjects.RichChat;
        var log = await Context.NewPageAsync();
        await BlazorCircuit.OpenAsync(Page, "/dialogs");
        await ConversationList.OpenAsync(Page, ConversationList.Row(Page, chat));
        await StatTree.WaitUntilShownAsync(Page);
        var messagesBefore = await LiveChats.FigureAsync(StatisticsPage.Kpi(Page, "Messages"));
        await AppShell.MenuItem(Page, PrivateChats).ClickAsync();
        var count = ConversationList.Cell(ConversationList.Row(Page, chat), "Messages");
        await Expect(count).ToHaveTextAsync(Digits());
        var countBefore = await LiveChats.FigureAsync(count);
        var chatsBefore = await LiveChats.PrivateChatsAsync(Page);
        var readsBefore = await ApiLog.CountAsync(log, ApiLog.HistoryPage);

        // Act
        await ConversationList.RefreshAsync(Page);
        await Expect(LiveChats.PrivateChatsCount(Page)).ToContainTextAsync($"{chatsBefore + 1} private chats");
        await Expect(count).ToHaveTextAsync(LiveChats.Figure(countBefore + NewMessagesPerRefresh));
        await ConversationList.OpenAsync(Page, ConversationList.Row(Page, chat));
        await Page.WaitForURLAsync(url => new Uri(url).AbsolutePath.EndsWith("/statistics", StringComparison.Ordinal));
        await StatTree.WaitUntilShownAsync(Page);
        var readsAfter = await ApiLog.CountAsync(log, ApiLog.HistoryPage);

        // Assert
        await Expect(StatisticsPage.Kpi(Page, "Messages")).ToHaveTextAsync(LiveChats.Figure(messagesBefore + NewMessagesPerRefresh));
        var pagesOfTheChat = (countBefore + ProviderLimits.MessagePageSize - 1) / ProviderLimits.MessagePageSize;
        Assert.InRange(readsAfter - readsBefore, 1, pagesOfTheChat - 1);
    }

    [E2EFact]
    public async Task RefreshAskedTwiceAtOnce_RunsOnce_AndTheButtonWaitsForIt()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, Account);
        await BlazorCircuit.OpenAsync(Page, "/dialogs");
        var button = ConversationList.RefreshButton(Page);
        await Expect(button).ToBeEnabledAsync();
        var chatsBefore = await LiveChats.PrivateChatsAsync(Page);
        await button.EvaluateAsync(
            "button => { window.__refreshBlocked = false; new MutationObserver(() => { if (button.disabled) window.__refreshBlocked = true; }).observe(button, { attributes: true }); }");
        await button.ClickAsync();
        var item = ConversationList.RefreshItem(Page);
        await Expect(item).ToBeVisibleAsync();

        // Act
        await item.EvaluateAsync("item => { item.click(); item.click(); }");
        await Expect(LiveChats.PrivateChatsCount(Page)).ToContainTextAsync($"{chatsBefore + 1} private chats");
        await Expect(button).ToBeEnabledAsync();

        // Assert
        Assert.True(await Page.EvaluateAsync<bool>("() => window.__refreshBlocked"), "The button never stood disabled while the list refreshed.");
        Assert.Equal(chatsBefore + 1, await LiveChats.PrivateChatsAsync(Page));
    }

    [E2EFact]
    public async Task AfterARefresh_GlobalNamesTheChatsWithNewMessages_AndWithAFreshList_ShowsQuietAndCoolingSignals()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, Account);
        var check = new PageCheck(App, "live refresh:global", SyntheticConversationProviderInfo.MessengerDisplayName);
        await check.RunAsync(() => GlobalRun.RunAsync(Page, check), () => "Global › run");
        await BlazorCircuit.OpenAsync(Page, "/dialogs");
        var chatsBefore = await LiveChats.PrivateChatsAsync(Page);
        await ConversationList.RefreshAsync(Page);
        await Expect(LiveChats.PrivateChatsCount(Page)).ToContainTextAsync($"{chatsBefore + 1} private chats");
        await Expect(ConversationList.RefreshButton(Page)).ToBeEnabledAsync();

        // Act
        var groups = await StaleChatsAsync("groups");
        var privateChats = await StaleChatsAsync("private");
        await StatTree.OpenPathAsync(Page, "Signals & changes");

        // Assert
        Assert.Contains(WalkSubjects.RichChat, privateChats);
        Assert.Contains(WorldGenerator.SmallGroupName, groups);
        await Expect(Page.Locator(".chat-list-refresh-note")).ToHaveCountAsync(0);
        await Expect(Page.Locator(".global-signals__section .ant-card-head-title:is(:text-is(\"Gone quiet\"), :text-is(\"Cooling down\"))").First)
            .ToBeVisibleAsync();
        check.AssertClean();
    }

    /// <summary>The chats the freshness banner of the scope's statistics names as having new messages.</summary>
    private async Task<IReadOnlyList<string>> StaleChatsAsync(string scope)
    {
        await BlazorCircuit.OpenAsync(Page, $"{GlobalRun.Statistics}?scope={scope}");
        var banner = Page.Locator(".global-stats-freshness");
        await Expect(banner).ToContainTextAsync("new messages");
        await banner.Locator("button").Filter(new LocatorFilterOptions { HasText = "Which chats?" }).ClickAsync();
        var names = Page.Locator(".ant-popover:not(.ant-popover-hidden) li");
        await Expect(names.First).ToBeVisibleAsync();
        return [.. (await names.AllInnerTextsAsync()).Select(name => name.Trim())];
    }

    [GeneratedRegex(@"^\s*[\d,]+\s*$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Digits();
}
