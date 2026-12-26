using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Channels;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Channels;

public class ChannelSimpleViewTests
{
    private const string ChannelId = "chan1";
    private const string Route = "/channels/chan1/statistics";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SimpleView_ShowsFiveTabsInOneRow_WithOrWithoutSignatures(bool signed)
    {
        // Act
        var page = Open(simple: true, signed: signed);

        // Assert
        page.GetRow().Select(item => item.Title).Should().Equal("Overview", "Posts", "Content", "Highlights", "Post search");
        page.GetRow().Should().OnlyContain(item => !item.IsGuest);
        page.GetActiveRowTabKey().Should().Be("overview");
    }

    [Fact]
    public void AnAddressedTabOutsideTheRow_StandsInItAsAGuest_InItsPlaceInTheTree()
    {
        // Act
        var page = Open(simple: true, signed: true, query: "?tab=authors");

        // Assert
        page.GetRow().Select(item => item.PaneKey).Should().Equal("overview", "posts", "content", "authors", "highlights", "messages");
        page.GetRow().Single(item => item.IsGuest).Title.Should().Be("Authors");
        page.GetActiveRowTabKey().Should().Be("authors");
    }

    [Fact]
    public void AnUnsignedChannel_OpensOverviewForTheAuthorsAddress_AsTheFullViewDoes()
    {
        // Act
        var page = Open(simple: true, signed: false, query: "?tab=authors");

        // Assert
        page.GetRow().Should().OnlyContain(item => !item.IsGuest);
        page.GetActiveRowTabKey().Should().Be("overview");
    }

    [Fact]
    public void Debug_StaysOutOfTheRow_AndOpensOnlyAsAGuest()
    {
        // Act
        var row = Open(simple: true, signed: false, showDebug: true);
        var addressed = Open(simple: true, signed: false, showDebug: true, query: "?tab=debug");

        // Assert
        row.GetRow().Select(item => item.PaneKey).Should().NotContain("debug");
        addressed.GetRow().Single(item => item.IsGuest).PaneKey.Should().Be("debug");
    }

    [Fact]
    public void LeavingAGuest_TakesItOutOfTheRow_AndWritesTheTabIntoTheAddress()
    {
        // Arrange
        var page = Open(simple: true, signed: false, query: "?tab=engagement");

        // Act
        page.ClickRowTab("posts");

        // Assert
        page.GetRow().Should().OnlyContain(item => !item.IsGuest);
        page.TestNavigation.LastUri.Should().Be(Route + "?tab=posts");
        page.TestNavigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public void SwitchingTheView_KeepsTheOpenTab_AndStartsTheStripAnew()
    {
        // Arrange
        var page = Open(simple: false, signed: false, query: "?tab=engagement");
        var fullKey = page.GetTabsKey();

        // Act
        page.SwitchView(simple: true);

        // Assert
        page.GetActiveRowTabKey().Should().Be("engagement");
        page.GetRow().Single(item => item.IsGuest).Title.Should().Be("Engagement");
        page.GetTabsKey().Should().NotBe(fullKey);
    }

    [Fact]
    public void SimpleView_ListsTheRowOnTheStickyStrip()
    {
        // Act
        var page = Open(simple: true, signed: false, query: "?tab=time");

        // Assert
        var tabs = page.GetPageTabs();
        tabs.Select(tab => tab.Title).Should().Equal("Overview", "Posts", "Content", "Time", "Highlights", "Post search");
        tabs.Single(tab => tab.Title == "Time").Url.Should().Be(Route + "?tab=time");
    }

    [Fact]
    public void FullView_ListsTheWholeTree()
    {
        // Act
        var page = Open(simple: false, signed: true);

        // Assert
        page.GetPageTabs().Select(tab => tab.Title).Should().Equal(
            "Overview", "Posts", "Engagement", "Content", "Time", "Over time", "Authors", "Highlights", "Post search");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheStickyStrip_KeepsItsList_UntilTheOpenTabChangesTheRow(bool simple)
    {
        // Arrange
        var page = Open(simple, signed: true);
        var listed = page.GetPageTabs();

        // Act
        var listedAgain = page.GetPageTabs();
        page.TakeAddress("http://localhost" + Route + "?tab=authors");
        var afterAGuest = page.GetPageTabs();

        // Assert
        listedAgain.Should().BeSameAs(listed);
        if (simple)
            afterAGuest.Should().NotBeSameAs(listed).And.Contain(tab => tab.Title == "Authors");
        else
            afterAGuest.Should().BeSameAs(listed);
    }

    private static Page Open(bool simple, bool signed, bool showDebug = false, string query = "")
    {
        var appState = new ScopedAppState
        {
            Channels = [new DtoChannel { Id = ChannelId, Title = "Dev News" }],
            Settings = UserSettings.Default.With(UserSettings.SimpleView, simple).With(UserSettings.ShowDebugTab, showDebug),
        };
        var statistics = new ChannelAnalysisResult(
            ChannelId,
            "Dev News",
            [Post("p1", new DateTime(2024, 1, 1, 9, 0, 0), text: "first post", views: 500, postAuthor: signed ? "Ann" : string.Empty)],
            new StatisticsConfiguration(),
            subscribersCount: 10);
        appState.Residency.PublishChannelStatistics(ResidencyKeys.ForChannel(ChannelId), statistics);

        var page = new Page();
        page.Open(appState, new TestNavigationManager("http://localhost" + Route + query));
        return page;
    }

    private sealed class Page : ChannelStatsComponent
    {
        public TestNavigationManager TestNavigation { get; private set; } = default!;

        public void Open(ScopedAppState appState, TestNavigationManager navigation)
        {
            AppState = appState;
            ChannelId = ChannelSimpleViewTests.ChannelId;
            Navigation = TestNavigation = navigation;
            OnParametersSet();
        }

        public void SwitchView(bool simple)
        {
            AppState.Settings = AppState.Settings.With(UserSettings.SimpleView, simple);
            OnParametersSet();
        }

        public void ClickRowTab(string paneKey) => OnRowTabChanged(paneKey);

        public IReadOnlyList<StatTabRowItem> GetRow() => RowTabs;

        public string GetActiveRowTabKey() => ActiveRowTabKey;

        public object GetTabsKey() => TabsKey;

        public IReadOnlyList<PageTabLink> GetPageTabs() => PageTabs;

        public new bool TakeAddress(string location) => base.TakeAddress(location);
    }
}
