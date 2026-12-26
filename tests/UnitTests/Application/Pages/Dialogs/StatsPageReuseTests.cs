using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Channels;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

/// <summary>Blazor keeps a statistics page across a navigation to the same page of another conversation.</summary>
public class StatsPageReuseTests
{
    [Fact]
    public void DialogPage_ReusedForAChatThatIsNotLoaded_LeadsToItsLoadingPage_KeepingTheQuery()
    {
        // Arrange
        var page = OpenDialogPage(out _);

        // Act
        page.ReuseFor("other", "?tab=text");

        // Assert
        page.TestNavigation.LastUri.Should().Be("/dialogs/other/loading?tab=text");
        page.TestNavigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public void DialogPage_ReusedForALoadedChat_StaysOnItsStatistics()
    {
        // Arrange
        var page = OpenDialogPage(out var appState);
        appState.Residency.PublishStatistics("other", DialogStatsFixture.BuildPrivate(dialogId: "other"));

        // Act
        page.ReuseFor("other");

        // Assert
        page.TestNavigation.LastUri.Should().Be("/dialogs/other/statistics");
    }

    [Fact]
    public void DialogPage_ReusedForAnEmptyChat_StaysOnItsStatistics()
    {
        // Arrange
        var page = OpenDialogPage(out var appState);
        appState.Residency.MarkEmptyConversation("other", EmptyConversationKind.NoMessages);

        // Act
        page.ReuseFor("other");

        // Assert
        page.TestNavigation.LastUri.Should().Be("/dialogs/other/statistics");
    }

    [Fact]
    public void DialogPage_WhoseStatisticsWereCleared_LeadsToItsLoadingPageWithItsNextRender_KeepingTheQuery()
    {
        // Arrange
        var page = OpenDialogPage(out var appState);
        page.PickPeriod(AnalysisPeriod.OfYear(2025));

        // Act
        appState.Residency.ClearCalculatedStatistics();
        page.Render();

        // Assert
        page.TestNavigation.LastUri.Should().StartWith("/dialogs/p/loading?").And.Contain("period=2025");
        page.TestNavigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public void DialogPage_OpenedForAChatThatIsNotLoaded_LeavesTheRedirectToItsFirstRender()
    {
        // Arrange
        var page = new DialogPage();

        // Act
        page.Open(new ScopedAppState(), "p", new TestNavigationManager("http://localhost/dialogs/p/statistics"));

        // Assert
        page.TestNavigation.Visits.Should().BeEmpty();
    }

    [Fact]
    public void ChannelPage_ReusedForAChannelThatIsNotLoaded_LeadsToItsLoadingPage()
    {
        // Arrange
        var page = OpenChannelPage(out _);

        // Act
        page.ReuseFor("other", "?tab=posts");

        // Assert
        page.TestNavigation.LastUri.Should().Be("/channels/other/loading?tab=posts");
        page.TestNavigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public void ChannelPage_ReusedForALoadedOrEmptyChannel_StaysOnItsStatistics()
    {
        // Arrange
        var loaded = OpenChannelPage(out var loadedState);
        loadedState.Residency.PublishChannelStatistics(ResidencyKeys.ForChannel("other"), Channel("other"));
        var empty = OpenChannelPage(out var emptyState);
        emptyState.Residency.MarkEmptyConversation(ResidencyKeys.ForChannel("other"), EmptyConversationKind.NoMessages);

        // Act
        loaded.ReuseFor("other");
        empty.ReuseFor("other");

        // Assert
        loaded.TestNavigation.LastUri.Should().Be("/channels/other/statistics");
        empty.TestNavigation.LastUri.Should().Be("/channels/other/statistics");
    }

    [Fact]
    public void ChannelPage_PutsAClickedTabInItsAddress_WithoutAHistoryEntry()
    {
        // Arrange
        var page = OpenChannelPage(out _);

        // Act
        page.ClickTab("posts");

        // Assert
        page.TestNavigation.LastUri.Should().Be("/channels/c/statistics?tab=posts");
        page.TestNavigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public void ChannelPage_OpensTheTabItsAddressNames()
    {
        // Arrange
        var appState = new ScopedAppState();
        appState.Residency.PublishChannelStatistics(ResidencyKeys.ForChannel("c"), Channel("c"));
        var page = new ChannelPage();

        // Act
        page.Open(appState, "c", new TestNavigationManager("http://localhost/channels/c/statistics?tab=time"));

        // Assert
        page.GetActiveTabKey().Should().Be("time");
    }

    [Fact]
    public void ChannelPage_FollowsALinkToAnotherTab()
    {
        // Arrange
        var page = OpenChannelPage(out _);

        // Act
        var rendersAgain = page.TakeAddress("http://localhost/channels/c/statistics?tab=time");

        // Assert
        rendersAgain.Should().BeTrue();
        page.GetActiveTabKey().Should().Be("time");
    }

    [Fact]
    public void ChannelPage_TakesItsOwnTabFlip_WithoutRenderingAgain()
    {
        // Arrange
        var page = OpenChannelPage(out _);
        page.ClickTab("posts");

        // Act
        var rendersAgain = page.TakeAddress(page.TestNavigation.Uri);

        // Assert
        rendersAgain.Should().BeFalse();
        page.GetActiveTabKey().Should().Be("posts");
    }

    [Fact]
    public void ChannelPage_ListsItsTabsWithTheAddressesThatOpenThem()
    {
        // Arrange
        var page = OpenChannelPage(out _);

        // Act
        var tabs = page.GetPageTabs();

        // Assert
        tabs.Should().Contain(tab => tab.Title == "Over time" && tab.Url == "/channels/c/statistics?tab=trends");
        tabs.Should().OnlyContain(tab => tab.SubTabs.Count == 0);
    }

    [Fact]
    public void DialogPage_FollowsALinkToASubTab_InThePeriodItNames()
    {
        // Arrange
        var page = OpenDialogPage(out _);

        // Act
        var rendersAgain = page.TakeAddress("http://localhost/dialogs/p/statistics?tab=text&sub=wordComparison&period=2025");

        // Assert
        rendersAgain.Should().BeTrue();
        page.GetShownTab().Should().Be(("text", "wordComparison"));
        page.GetPeriod().Should().Be(AnalysisPeriod.OfYear(2025));
    }

    [Fact]
    public void DialogPage_IgnoresTheAddressOfAnotherChat()
    {
        // Arrange
        var page = OpenDialogPage(out _);

        // Act
        var rendersAgain = page.TakeAddress("http://localhost/dialogs/other/statistics?tab=text");

        // Assert
        rendersAgain.Should().BeFalse();
        page.GetShownTab().TabKey.Should().Be("overview");
    }

    private static DialogPage OpenDialogPage(out ScopedAppState appState)
    {
        appState = new ScopedAppState();
        appState.Residency.PublishStatistics("p", DialogStatsFixture.BuildPrivate());

        var page = new DialogPage();
        page.Open(appState, "p", new TestNavigationManager("http://localhost/dialogs/p/statistics"));
        return page;
    }

    private static ChannelPage OpenChannelPage(out ScopedAppState appState)
    {
        appState = new ScopedAppState();
        appState.Residency.PublishChannelStatistics(ResidencyKeys.ForChannel("c"), Channel("c"));

        var page = new ChannelPage();
        page.Open(appState, "c", new TestNavigationManager("http://localhost/channels/c/statistics"));
        return page;
    }

    private static ChannelAnalysisResult Channel(string id) =>
        new(id, "Dev News", [Post("p1", new DateTime(2024, 1, 1, 9, 0, 0), text: "first post", views: 500)], new StatisticsConfiguration(), subscribersCount: 10);

    private sealed class DialogPage : DialogStatsComponent
    {
        public TestNavigationManager TestNavigation { get; private set; } = default!;

        public void Open(ScopedAppState appState, string dialogId, TestNavigationManager navigation)
        {
            AppState = appState;
            DialogId = dialogId;
            Navigation = TestNavigation = navigation;
            OnParametersSet();
        }

        public void ReuseFor(string dialogId, string query = "")
        {
            TestNavigation.NavigateTo($"/dialogs/{dialogId}/statistics{query}");
            DialogId = dialogId;
            OnParametersSet();
            Render();
        }

        public void Render() => OnAfterRender(firstRender: false);

        public void PickPeriod(AnalysisPeriod period) => OnPeriodChanged(period);

        public new bool TakeAddress(string location) => base.TakeAddress(location);

        public (string TabKey, string? SubTabKey) GetShownTab() => ShownTab;

        public AnalysisPeriod GetPeriod() => Period;
    }

    private sealed class ChannelPage : ChannelStatsComponent
    {
        public TestNavigationManager TestNavigation { get; private set; } = default!;

        public void Open(ScopedAppState appState, string channelId, TestNavigationManager navigation)
        {
            AppState = appState;
            ChannelId = channelId;
            Navigation = TestNavigation = navigation;
            OnParametersSet();
        }

        public void ReuseFor(string channelId, string query = "")
        {
            TestNavigation.NavigateTo($"/channels/{channelId}/statistics{query}");
            ChannelId = channelId;
            OnParametersSet();
            OnAfterRender(firstRender: false);
        }

        public void ClickTab(string key) => OnTabChanged(key);

        public string GetActiveTabKey() => ActiveTabKey;

        public new bool TakeAddress(string location) => base.TakeAddress(location);

        public IReadOnlyList<PageTabLink> GetPageTabs() => PageTabs;
    }
}
