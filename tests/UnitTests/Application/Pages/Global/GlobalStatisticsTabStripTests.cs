using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global;

public class GlobalStatisticsTabStripTests
{
    [Theory]
    [InlineData("aggregates", "media")]
    [InlineData("relationships", "leagues")]
    [InlineData("relationships", "styleLanguage")]
    public void OpensTheTabAndSubTabNamedInTheAddress(string tabKey, string subTabKey)
    {
        // Act
        var page = BuildPage($"?scope=private&tab={tabKey}&sub={subTabKey}");

        // Assert
        page.GetActiveTabKey().Should().Be(tabKey);
        page.GetActiveSubTabKey(tabKey).Should().Be(subTabKey);
    }

    [Theory]
    [InlineData("?scope=private&tab=aggregates")]
    [InlineData("?scope=private&tab=aggregates&sub=")]
    [InlineData("?scope=private&tab=aggregates&sub=overview")]
    [InlineData("?scope=private&tab=aggregates&sub=MEDIA")]
    public void OpensCounts_ForAMissingOrUnknownSubTab(string query)
    {
        // Act
        var page = BuildPage(query);

        // Assert
        page.GetActiveSubTabKey("aggregates").Should().Be("counts");
    }

    [Fact]
    public void ALeafTab_HasNoSubTab_AndWritesNoneIntoTheAddress()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=aggregates&sub=text");

        // Act
        page.ClickTab("records");

        // Assert
        page.GetActiveSubTabKey("records").Should().BeNull();
        page.TestNavigation.LastUri.Should().EndWith("/global/statistics?scope=private&tab=records");
    }

    [Fact]
    public void WritesTheClickedTabAndItsFirstSubTabIntoTheAddress_WithoutAHistoryEntry()
    {
        // Arrange
        var page = BuildPage(string.Empty);

        // Act
        page.ClickTab("aggregates");

        // Assert
        page.TestNavigation.LastUri.Should().EndWith("/global/statistics?scope=private&tab=aggregates&sub=counts");
        page.TestNavigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public void ReopensTheSubTabTheUserLeft_WhenComingBackToItsParent()
    {
        // Arrange
        var page = BuildPage(string.Empty);
        page.ClickTab("aggregates");
        page.ClickSubTab("aggregates", "time");

        // Act
        page.ClickTab("overTime");
        page.ClickTab("aggregates");

        // Assert
        page.GetActiveSubTabKey("aggregates").Should().Be("time");
        page.TestNavigation.LastUri.Should().EndWith("?scope=private&tab=aggregates&sub=time");
    }

    [Fact]
    public async Task AScopeSwitch_KeepsTheOpenSubTab()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=aggregates&sub=text");

        // Act
        await page.SwitchScopeAsync("groups");

        // Assert
        page.GetActiveSubTabKey("aggregates").Should().Be("text");
        page.TestNavigation.LastUri.Should().EndWith("/global/statistics?scope=groups&tab=aggregates&sub=text");
    }

    [Theory]
    [InlineData("private", "Style & language")]
    [InlineData("groups", "Languages")]
    public void NamesTheStyleAndLanguageTabByScope(string scopeKey, string title)
    {
        // Act
        var page = BuildPage($"?scope={scopeKey}&tab=relationships");

        // Assert
        page.GetSubTabTitle("relationships", "styleLanguage").Should().Be(title);
        page.GetSubTabTitle("relationships", "leagues").Should().Be("Leagues");
    }

    [Fact]
    public async Task AScopeSwitch_RenamesTheStyleAndLanguageTab_AndKeepsItOpen()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=relationships&sub=styleLanguage");

        // Act
        await page.SwitchScopeAsync("groups");

        // Assert
        page.GetSubTabTitle("relationships", "styleLanguage").Should().Be("Languages");
        page.GetActiveSubTabKey("relationships").Should().Be("styleLanguage");
        page.TestNavigation.LastUri.Should().EndWith("/global/statistics?scope=groups&tab=relationships&sub=styleLanguage");
    }

    [Fact]
    public void DoesNotNavigate_WhenTheStripReportsTheTabTheAddressOpened()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=overview");
        page.TakeAddress("http://localhost/global/statistics?scope=private&tab=records");

        // Act
        page.ClickTab("records");

        // Assert
        page.TestNavigation.LastUri.Should().BeNull();
        page.GetActiveTabKey().Should().Be("records");
    }

    [Fact]
    public void DoesNotNavigate_WhenTheActiveSubTabIsReported()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=aggregates&sub=media");

        // Act
        page.ClickSubTab("aggregates", "media");

        // Assert
        page.TestNavigation.LastUri.Should().BeNull();
    }

    [Fact]
    public void ASubTabPickedOnAHiddenParent_WaitsForItsParentToOpen()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=overview");

        // Act
        page.ClickSubTab("aggregates", "media");

        // Assert
        page.TestNavigation.LastUri.Should().BeNull();
        page.GetActiveSubTabKey("aggregates").Should().Be("media");
    }

    [Fact]
    public void FollowsALinkToASubTabOfTheShownScope()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=overview");

        // Act
        var rendersAgain = page.TakeAddress("http://localhost/global/statistics?scope=private&tab=relationships&sub=leagues");

        // Assert
        rendersAgain.Should().BeTrue();
        page.GetActiveTabKey().Should().Be("relationships");
        page.GetActiveSubTabKey("relationships").Should().Be("leagues");
    }

    [Theory]
    [InlineData("http://localhost/global/statistics?scope=private&tab=overview")]
    [InlineData("http://localhost/global/statistics?scope=private")]
    [InlineData("http://localhost/global/statistics")]
    [InlineData("http://localhost/global/loading?scope=groups")]
    public void StaysPut_ForAnAddressOfWhatItShows_OrOfAnotherPage(string location)
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=overview");

        // Act
        var rendersAgain = page.TakeAddress(location);

        // Assert
        rendersAgain.Should().BeFalse();
        page.GetActiveTabKey().Should().Be("overview");
        page.GetScopeKey().Should().Be("private");
    }

    [Fact]
    public void AnAddressWithoutATab_OpensTheFirst()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=records");

        // Act
        var rendersAgain = page.TakeAddress("http://localhost/global/statistics?scope=private");

        // Assert
        rendersAgain.Should().BeTrue();
        page.GetActiveTabKey().Should().Be("overview");
    }

    [Fact]
    public void AnAddressOfTheOtherScope_OpensItsTab_WithoutTheHighlight()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=overview");
        page.Highlight("0:5");

        // Act
        var rendersAgain = page.TakeAddress("http://localhost/global/statistics?scope=groups&tab=records");

        // Assert
        rendersAgain.Should().BeTrue();
        page.GetScopeKey().Should().Be("groups");
        page.GetActiveTabKey().Should().Be("records");
        page.GetHighlight().Should().BeNull();
    }

    [Fact]
    public void AnAddressOfTheShownTab_WithOtherComparedChats_TakesThem()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=chats&sub=comparison&cmp=0:5,0:6");
        page.Highlight("0:5");

        // Act
        var rendersAgain = page.TakeAddress("http://localhost/global/statistics?scope=private&tab=chats&sub=comparison");
        page.ClickTab("records");

        // Assert
        rendersAgain.Should().BeTrue();
        page.TestNavigation.LastUri.Should().EndWith("/global/statistics?scope=private&tab=records");
        page.GetHighlight().Should().Be("0:5");
    }

    [Fact]
    public void ListsItsTabs_WithAddressesThatKeepTheScope_AndTheScopesTitles()
    {
        // Arrange
        var page = BuildPage("?scope=groups&tab=overview");

        // Act
        var relationships = page.GetPageTabs().Single(tab => tab.Title == "Relationships");

        // Assert
        relationships.Url.Should().EndWith("/global/statistics?scope=groups&tab=relationships");
        relationships.SubTabs.Select(subTab => subTab.Title).Should().Equal("Lifecycle", "Leagues", "Languages");
        relationships.SubTabs[1].Url.Should().EndWith("/global/statistics?scope=groups&tab=relationships&sub=leagues");
    }

    [Fact]
    public void SimpleView_ShowsFiveTabsInOneRow()
    {
        // Act
        var page = BuildPage("?scope=private", simple: true);

        // Assert
        page.GetRow().Select(item => item.Title).Should().Equal("Overview", "Signals & changes", "Chats", "Over time", "Records");
        page.GetRow().Select(item => item.PaneKey).Should().Equal("overview", "signals", "chats/comparison", "overTime", "records");
        page.GetRow().Should().OnlyContain(item => !item.IsGuest);
        page.GetActiveRowTabKey().Should().Be("overview");
    }

    [Fact]
    public void EveryTabOfTheSimpleView_NamesATabWithoutSubTabs_OrAGroupsFirstSubTab()
    {
        foreach (var pick in TestPage.GetSimpleViewTabs())
        {
            var tab = TestPage.GetTabs().Should().ContainSingle(tab => tab.Key == pick.TabKey, pick.TabKey).Subject;
            (tab.Children.Count == 0 ? null : tab.Children[0].Key).Should().Be(pick.SubTabKey,
                "a group opens its first sub-tab in the full view, and a switch of the view keeps the shown tab");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Chats_OpensItsComparison_InBothViews(bool simple)
    {
        // Act
        var page = BuildPage("?scope=private&tab=chats", simple);

        // Assert
        page.GetActiveTabKey().Should().Be("chats");
        page.GetActiveSubTabKey("chats").Should().Be("comparison");
    }

    [Fact]
    public void TheBreakdownOfChats_JoinsTheSimpleRowAsAGuest_BesideTheComparison()
    {
        // Act
        var page = BuildPage("?scope=private&tab=chats&sub=breakdown", simple: true);

        // Assert
        page.GetRow().Single(item => item.IsGuest).Title.Should().Be("Chats › Breakdown");
        page.GetRow().Select(item => item.PaneKey).Should().Equal(
            "overview", "signals", "chats/comparison", "chats/breakdown", "overTime", "records");
        page.GetActiveRowTabKey().Should().Be("chats/breakdown");
    }

    [Theory]
    [InlineData("?scope=private&tab=aggregates&sub=media", "aggregates/media", "Aggregates › Media")]
    [InlineData("?scope=private&tab=relationships&sub=leagues", "relationships/leagues", "Relationships › Leagues")]
    [InlineData("?scope=private&tab=aggregates", "aggregates/counts", "Aggregates › Counts")]
    public void ATabOutsideTheRow_OpensAsAGuest_NamedWithItsGroup_InItsPlaceInTheTree(string query, string paneKey, string title)
    {
        // Act
        var page = BuildPage(query, simple: true);

        // Assert
        var guest = page.GetRow().Single(item => item.IsGuest);
        guest.PaneKey.Should().Be(paneKey);
        guest.Title.Should().Be(title);
        page.GetActiveRowTabKey().Should().Be(paneKey);
        page.GetRow().Select(item => item.PaneKey).Should().Equal(
            paneKey.StartsWith("aggregates", StringComparison.Ordinal)
                ? ["overview", "signals", "chats/comparison", paneKey, "overTime", "records"]
                : ["overview", "signals", "chats/comparison", "overTime", paneKey, "records"]);
    }

    [Fact]
    public void LeavingAGuest_TakesItOutOfTheRow()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=aggregates&sub=media", simple: true);

        // Act
        page.ClickRowTab("records");

        // Assert
        page.GetRow().Should().OnlyContain(item => !item.IsGuest);
        page.GetActiveRowTabKey().Should().Be("records");
        page.TestNavigation.LastUri.Should().EndWith("/global/statistics?scope=private&tab=records");
        page.TestNavigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public void ATabOfTheRow_WritesTheAddressTheFullViewWrites_WithTheScopeColumnsAndComparedChats()
    {
        // Arrange
        var columns = ChatTableColumns.ToQueryValue(ChatTableColumns.DefaultKeys(isGroup: true).Take(3).ToList());
        var query = $"?scope=groups&tab=overview&cols={columns}&cmp=1:5,1:6";
        var simple = BuildPage(query, simple: true);
        var full = BuildPage(query, simple: false);

        // Act
        simple.ClickRowTab("overTime");
        full.ClickTab("overTime");

        // Assert
        simple.TestNavigation.LastUri.Should().Be(full.TestNavigation.LastUri);
        simple.TestNavigation.LastUri.Should().Contain("?scope=groups&tab=overTime&cols=").And.EndWith("&cmp=1:5,1:6");
    }

    [Fact]
    public async Task AScopeSwitchOnAGuest_KeepsIt_AndNamesItForTheScope()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=relationships&sub=styleLanguage", simple: true);
        var privateTitle = page.GetRow().Single(item => item.IsGuest).Title;

        // Act
        await page.SwitchScopeAsync("groups");

        // Assert
        privateTitle.Should().Be("Relationships › Style & language");
        page.GetRow().Single(item => item.IsGuest).Title.Should().Be("Relationships › Languages");
        page.GetActiveRowTabKey().Should().Be("relationships/styleLanguage");
        page.TestNavigation.LastUri.Should().EndWith("/global/statistics?scope=groups&tab=relationships&sub=styleLanguage");
    }

    [Fact]
    public void SwitchingTheView_KeepsTheOpenTab_AndStartsTheStripAnew()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=aggregates&sub=time", simple: false);
        var fullKey = page.GetTabsKey();

        // Act
        page.SwitchView(simple: true);

        // Assert
        page.GetActiveRowTabKey().Should().Be("aggregates/time");
        page.GetRow().Single(item => item.IsGuest).Title.Should().Be("Aggregates › Time");
        page.GetTabsKey().Should().NotBe(fullKey);
    }

    [Fact]
    public void SimpleView_ListsTheRowOnTheStickyStrip_WithAddressesThatKeepTheScope()
    {
        // Act
        var page = BuildPage("?scope=groups&tab=aggregates&sub=media", simple: true);

        // Assert
        var tabs = page.GetPageTabs();
        tabs.Select(tab => tab.Title).Should().Equal(page.GetRow().Select(item => item.Title));
        tabs.Should().OnlyContain(tab => tab.SubTabs.Count == 0);
        tabs.Single(tab => tab.Title == "Aggregates › Media").Url
            .Should().EndWith("/global/statistics?scope=groups&tab=aggregates&sub=media");
    }

    [Fact]
    public void AFollowedLinkToATabOutsideTheRow_OpensItAsAGuest()
    {
        // Arrange
        var page = BuildPage("?scope=private&tab=overview", simple: true);

        // Act
        var rendersAgain = page.TakeAddress("http://localhost/global/statistics?scope=private&tab=relationships&sub=leagues");

        // Assert
        rendersAgain.Should().BeTrue();
        page.GetRow().Single(item => item.IsGuest).Title.Should().Be("Relationships › Leagues");
    }

    private static TestPage BuildPage(string query, bool simple = false)
    {
        var page = new TestPage();
        page.Open(new TestNavigationManager($"http://localhost/global/statistics{query}"), simple);
        return page;
    }

    private sealed class TestPage : GlobalStatisticsComponent
    {
        public TestNavigationManager TestNavigation { get; private set; } = default!;

        public void Open(TestNavigationManager navigation, bool simple)
        {
            AppState = new ScopedAppState();
            AppState.Settings = AppState.Settings.With(UserSettings.SimpleView, simple);
            Navigation = TestNavigation = navigation;
            OnInitialized();
        }

        public void SwitchView(bool simple) => AppState.Settings = AppState.Settings.With(UserSettings.SimpleView, simple);

        public IReadOnlyList<StatTabRowItem> GetRow() => RowTabs;
        public string GetActiveRowTabKey() => ActiveRowTabKey;
        public void ClickRowTab(string paneKey) => OnRowTabChanged(paneKey);
        public object GetTabsKey() => TabsKey;
        public static IReadOnlyList<StatTabPick> GetSimpleViewTabs() => SimpleViewTabs;
        public static IReadOnlyList<StatTabDefinition> GetTabs() => TabDefinitions;

        public string GetActiveTabKey() => ActiveTabKey;
        public string? GetActiveSubTabKey(string tabKey) => ActiveSubTabKey(Tab(tabKey));
        public void ClickTab(string key) => OnTabChanged(key);
        public void ClickSubTab(string parentKey, string key) => OnSubTabChanged(Tab(parentKey), key);
        public string GetSubTabTitle(string parentKey, string key) => TitleOf(Tab(parentKey).Children.First(child => child.Key == key));
        public string GetScopeKey() => ScopeKey;
        public string? GetHighlight() => HighlightedChatId;
        public void Highlight(string chatKey) => HighlightedChatId = chatKey;
        public new bool TakeAddress(string location) => base.TakeAddress(location);
        public IReadOnlyList<PageTabLink> GetPageTabs() => PageTabs;

        public async Task SwitchScopeAsync(string scopeKey)
        {
            ScopeKey = scopeKey;
            await OnScopeChangedAsync();
        }

        private static StatTabDefinition Tab(string key) => TabDefinitions.First(tab => tab.Key == key);
    }
}
