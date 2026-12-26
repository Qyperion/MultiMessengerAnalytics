using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.TestData.Generation;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>What the session keeps of a chat it read, counted by the diagnostics page's log of the messenger's calls: on a
/// host of its own, so the log holds this account's calls alone. Each test reads a chat no other test of the class opens,
/// and puts back the setting it turns.</summary>
public class LiveCacheTests(OwnSyntheticHostPage app) : E2ETest(app), IClassFixture<OwnSyntheticHostPage>
{
    private static readonly SyntheticScenario Account = SyntheticScenarios.Normal;

    [E2EFact]
    public async Task AChatOpenedAgainInANewPage_ReadsNoHistoryAgain()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, Account);
        var chat = LiveChats.WithPartner(WorldGenerator.FadedPartner.FirstName);
        var before = await ApiLog.CountAsync(Page, ApiLog.HistoryPage);
        await LiveChats.OpenStatisticsAsync(Page, chat);
        var afterFirst = await ApiLog.CountAsync(Page, ApiLog.HistoryPage);

        // Act
        await LiveChats.OpenStatisticsAsync(Page, chat);
        var afterSecond = await ApiLog.CountAsync(Page, ApiLog.HistoryPage);

        // Assert
        Assert.True(afterFirst > before, $"The first opening read no page of the history ({before} before, {afterFirst} after).");
        Assert.Equal(afterFirst, afterSecond);
    }

    [E2EFact]
    public async Task TheCachePage_CountsAChatsHistory_AndClearingIt_MakesTheNextOpeningReadItAgain()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, Account);
        var chat = LiveChats.WithPartner("Nina");
        var storedBefore = await CachePage.EntriesAsync(Page, CachePage.PrivateMessages);
        await LiveChats.OpenStatisticsAsync(Page, chat);
        var stored = await CachePage.EntriesAsync(Page, CachePage.PrivateMessages);

        // Act
        await CachePage.ClearAsync(Page, CachePage.PrivateMessages);
        var beforeReopening = await ApiLog.CountAsync(Page, ApiLog.HistoryPage);
        await LiveChats.OpenStatisticsAsync(Page, chat);
        var afterReopening = await ApiLog.CountAsync(Page, ApiLog.HistoryPage);

        // Assert
        Assert.True(stored > storedBefore, $"The store kept nothing of the chat ({storedBefore} entries before, {stored} after).");
        Assert.True(afterReopening > beforeReopening, "The chat opened after the store was cleared read no page of its history.");
    }

    [E2EFact]
    public async Task WithKeepingTurnedOff_AChatOpenedAgainInANewPage_ReadsItsHistoryAgain()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, Account);
        var chat = LiveChats.WithPartner("Leo");
        await SettingsPage.SetSwitchAsync(Page, SettingsPage.KeepDownloadedData, on: false);
        try
        {
            await LiveChats.OpenStatisticsAsync(Page, chat);
            var afterFirst = await ApiLog.CountAsync(Page, ApiLog.HistoryPage);

            // Act
            await LiveChats.OpenStatisticsAsync(Page, chat);
            var afterSecond = await ApiLog.CountAsync(Page, ApiLog.HistoryPage);

            // Assert
            Assert.True(afterSecond > afterFirst, "The chat opened again with nothing kept read no page of its history.");
        }
        finally
        {
            await SettingsPage.SetSwitchAsync(Page, SettingsPage.KeepDownloadedData, on: true);
        }
    }

    [E2EFact]
    public async Task WhoReacted_AsksNothingWhileOff_AndOnceOn_TheGroupsReactionsNameTheirMembers()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, Account);
        var group = LiveChats.Named(WorldGenerator.SmallGroupName);
        var before = await ApiLog.CountAsync(Page, ApiLog.Reactors);
        await LiveChats.OpenStatisticsAsync(Page, group);
        var whileOff = await ApiLog.CountAsync(Page, ApiLog.Reactors);

        // Act
        await SettingsPage.SetSwitchAsync(Page, SettingsPage.FindWhoReacted, on: true);
        try
        {
            await LiveChats.OpenStatisticsAsync(Page, group);
            var whileOn = await ApiLog.CountAsync(Page, ApiLog.Reactors);
            await LiveChats.OpenStatisticsAsync(Page, group);
            await StatTree.OpenPathAsync(Page, "Interactions", "Reactions");

            // Assert
            Assert.Equal(before, whileOff);
            Assert.True(whileOn > whileOff, "Turned on, the group's load asked nobody who reacted.");
            await Expect(Page.Locator(".ant-tabs-tabpane-active .ant-tabs-tabpane-active :is(.stat-note, .stat-alert)").First)
                .ToContainTextAsync("attributed to a member");
        }
        finally
        {
            await SettingsPage.SetSwitchAsync(Page, SettingsPage.FindWhoReacted, on: false);
        }
    }
}
