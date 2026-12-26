using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

public class SimpleViewPageTests
{
    [Fact]
    public void SimpleView_DrawsOneRowOfTabsThatHoldAView()
    {
        // Arrange & Act
        var page = Open(simple: true);

        // Assert
        page.GetIsSimpleView().Should().BeTrue();
        page.GetRow().Should().OnlyContain(item => item.ComponentType != null && !item.IsGuest);
        page.GetActiveRowTabKey().Should().Be(DialogStatTabKeys.OverviewTabKey);
        page.GetPageTabs().Should().OnlyContain(tab => tab.SubTabs.Count == 0);
        page.GetPageTabs().Select(tab => tab.Title).Should().Equal(page.GetRow().Select(item => item.Title));
    }

    [Fact]
    public void FullView_DrawsTheWholeTree()
    {
        // Arrange & Act
        var page = Open(simple: false, query: "?tab=conversations");

        // Assert
        page.GetIsSimpleView().Should().BeFalse();
        page.GetShownTab().Should().Be((DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.SessionsTabKey));
        page.GetPageTabs().Should().BeEquivalentTo(page.GetTabLinks().Tree);
    }

    [Fact]
    public void AGroupAddressedWithoutASubTab_OpensItsTabOfTheRow()
    {
        // Arrange & Act
        var page = Open(simple: true, query: "?tab=conversations");

        // Assert
        page.GetShownTab().Should().Be((DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.InitiativeTabKey));
        page.GetRow().Should().OnlyContain(item => !item.IsGuest);
    }

    [Fact]
    public void ALinkToATabOutsideTheRow_OpensItAsAGuest_AndLeavingItTakesTheGuestOut()
    {
        // Arrange
        var page = Open(simple: true);
        page.TakeAddress("http://localhost/dialogs/p/statistics?tab=conversations&sub=balance");
        var guest = page.GetRow().Single(item => item.IsGuest);

        // Act
        page.ClickRowTab("text/wordsStats");

        // Assert
        guest.Title.Should().Be("Balance");
        page.GetRow().Should().OnlyContain(item => !item.IsGuest);
        page.GetActiveRowTabKey().Should().Be("text/wordsStats");
        page.TestNavigation.LastUri.Should().Be("/dialogs/p/statistics?tab=text&sub=wordsStats");
        page.TestNavigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public void ATabOfTheRow_HasTheAddressItHasInTheFullView()
    {
        // Arrange
        var simple = Open(simple: true);
        var full = Open(simple: false);

        // Act
        simple.ClickRowTab("text/wordsStats");
        full.ClickTab(DialogStatTabKeys.TextTabKey);

        // Assert
        simple.TestNavigation.LastUri.Should().Be(full.TestNavigation.LastUri).And.Be("/dialogs/p/statistics?tab=text&sub=wordsStats");
    }

    [Fact]
    public void SwitchingToTheSimpleView_KeepsTheOpenTab_AsAGuestWhenTheRowLeavesItOut()
    {
        // Arrange
        var page = Open(simple: false, query: "?tab=conversations");

        // Act
        page.SwitchView(simple: true);

        // Assert
        page.GetShownTab().Should().Be((DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.SessionsTabKey));
        page.GetRow().Single(item => item.IsGuest).Title.Should().Be("Sessions");
        page.TestNavigation.LastUri.Should().Be("/dialogs/p/statistics?tab=conversations&sub=sessionStats");
    }

    [Fact]
    public void SwitchingToTheFullView_KeepsTheOpenTab()
    {
        // Arrange
        var page = Open(simple: true, query: "?tab=conversations");

        // Act
        page.SwitchView(simple: false);

        // Assert
        page.GetShownTab().Should().Be((DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.InitiativeTabKey));
    }

    [Theory]
    [InlineData(true, "Time", null)]
    [InlineData(false, "Time", "Date statistics")]
    public void ALinkToATabOfTheRow_TakesTheRowsName_OnlyInTheSimpleView(bool simple, string tabTitle, string? title)
    {
        // Arrange
        var page = Open(simple);

        // Act
        var link = page.GetTabLinks().To(DialogStatTabKeys.TimeTabKey, DialogStatTabKeys.DateStatisticsTabKey);

        // Assert
        link.Should().Be(new StatTabLink(tabTitle, title, "/dialogs/p/statistics?tab=time&sub=dateStats"));
    }

    [Fact]
    public void ALinkToATabOutsideTheRow_KeepsTheTreesNames_InTheSimpleView()
    {
        // Arrange
        var page = Open(simple: true);

        // Act
        var link = page.GetTabLinks().To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.BalanceTabKey);

        // Assert
        (link?.Path).Should().Be("Conversations → Balance");
    }

    [Fact]
    public void SwitchingTheView_RenamesTheLinks()
    {
        // Arrange
        var page = Open(simple: true);
        var simpleName = page.GetTabLinks().To(DialogStatTabKeys.TrendsTabKey, DialogStatTabKeys.VolumeTrendsTabKey)?.Path;

        // Act
        page.SwitchView(simple: false);

        // Assert
        simpleName.Should().Be("Over time");
        (page.GetTabLinks().To(DialogStatTabKeys.TrendsTabKey, DialogStatTabKeys.VolumeTrendsTabKey)?.Path).Should().Be("Trends → Volume");
    }

    [Fact]
    public void SwitchingTheView_StartsTheStripAnew()
    {
        // Arrange
        var page = Open(simple: true);
        var simpleKey = page.GetTabsKey();

        // Act
        page.SwitchView(simple: false);

        // Assert
        page.GetTabsKey().Should().NotBe(simpleKey);
    }

    private static Page Open(bool simple, string query = "")
    {
        var appState = new ScopedAppState { Settings = simple ? UserSettings.Default | UserSettings.SimpleView : UserSettings.Default };
        appState.Residency.PublishStatistics("p", DialogStatsFixture.BuildPrivate());

        var page = new Page();
        page.Open(appState, "p", new TestNavigationManager("http://localhost/dialogs/p/statistics" + query));
        return page;
    }

    private sealed class Page : DialogStatsComponent
    {
        public TestNavigationManager TestNavigation { get; private set; } = default!;

        public void Open(ScopedAppState appState, string dialogId, TestNavigationManager navigation)
        {
            AppState = appState;
            DialogId = dialogId;
            Navigation = TestNavigation = navigation;
            OnParametersSet();
        }

        // The page takes a new view when its parameters or the circuit's state change; the parameters are the simpler path.
        public void SwitchView(bool simple)
        {
            AppState.Settings = AppState.Settings.With(UserSettings.SimpleView, simple);
            OnParametersSet();
        }

        public new bool TakeAddress(string location) => base.TakeAddress(location);

        public void ClickRowTab(string paneKey) => OnRowTabChanged(paneKey);

        public void ClickTab(string key) => OnTabChanged(key);

        public bool GetIsSimpleView() => IsSimpleView;

        public IReadOnlyList<StatTabRowItem> GetRow() => RowTabs;

        public string GetActiveRowTabKey() => ActiveRowTabKey;

        public (string TabKey, string? SubTabKey) GetShownTab() => ShownTab;

        public object GetTabsKey() => TabsKey;

        public StatTabLinks GetTabLinks() => TabLinksFor(FullStatistics!);

        public IReadOnlyList<PageTabLink> GetPageTabs() => PageTabsFor(FullStatistics!);
    }
}
