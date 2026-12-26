using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Navigation;

public class StatTabUrlStateTests
{
    private static readonly StatTabDefinition Leaf = Tab("overview");
    private static readonly StatTabDefinition Parent = Tab("text", Tab("words"), Tab("questions"));
    private static readonly IReadOnlyList<StatTabDefinition> Tabs = [Leaf, Parent];

    [Fact]
    public void FromUri_ReadsTabAndSubTab()
    {
        // Act
        var state = StatTabUrlState.FromUri("https://localhost/dialogs/1/statistics?tab=text&sub=questions");

        // Assert
        state.Should().Be(new StatTabUrlState("text", "questions"));
    }

    [Fact]
    public void FromUri_WithoutQuery_RequestsNothing()
    {
        // Act
        var state = StatTabUrlState.FromUri("https://localhost/dialogs/1/statistics");

        // Assert
        state.Should().Be(new StatTabUrlState(null, null));
    }

    [Fact]
    public void ResolveTab_ReturnsTheRequestedTab()
    {
        // Act & Assert
        StatTabUrlState.ResolveTab(Tabs, "text").Should().BeSameAs(Parent);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("members")]
    [InlineData("TEXT")]
    public void ResolveTab_FallsBackToTheFirstVisibleTab_ForAMissingKey(string? requestedKey)
    {
        // Act & Assert
        StatTabUrlState.ResolveTab(Tabs, requestedKey).Should().BeSameAs(Leaf);
    }

    [Fact]
    public void ResolveSubTabKey_ReturnsTheRequestedChild()
    {
        // Act & Assert
        StatTabUrlState.ResolveSubTabKey(Parent, "questions").Should().Be("questions");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("overview")]
    public void ResolveSubTabKey_FallsBackToTheFirstChild_ForAMissingKey(string? requestedKey)
    {
        // Act & Assert
        StatTabUrlState.ResolveSubTabKey(Parent, requestedKey).Should().Be("words");
    }

    [Fact]
    public void ResolveSubTabKey_IsNull_ForALeafTab()
    {
        // Act & Assert
        StatTabUrlState.ResolveSubTabKey(Leaf, "words").Should().BeNull();
    }

    [Fact]
    public void ToQuery_RoundTripsThroughFromUri()
    {
        // Act
        var leafQuery = StatTabUrlState.ToQuery("overview", null);
        var nestedQuery = StatTabUrlState.ToQuery("text", "questions");

        // Assert
        leafQuery.Should().Be("?tab=overview");
        nestedQuery.Should().Be("?tab=text&sub=questions");
        StatTabUrlState.FromUri("https://localhost/x" + nestedQuery).Should().Be(new StatTabUrlState("text", "questions"));
    }

    [Fact]
    public void FromUri_ReadsTheProfileMember()
    {
        // Act
        var state = StatTabUrlState.FromUri("https://localhost/dialogs/1/statistics?tab=members&sub=memberProfile&member=42");

        // Assert
        state.Should().Be(new StatTabUrlState("members", "memberProfile", "42"));
    }

    [Fact]
    public void ToQuery_EscapesTheMemberId()
    {
        // Act
        var query = StatTabUrlState.ToQuery("members", "memberProfile", "a b&c");

        // Assert
        query.Should().Be("?tab=members&sub=memberProfile&member=a%20b%26c");
        StatTabUrlState.FromUri("https://localhost/x" + query).MemberId.Should().Be("a b&c");
    }

    [Fact]
    public void ToQuery_WritesAPickedPeriod_AndNoneForAllTime()
    {
        // Act
        var year = StatTabUrlState.ToQuery("overview", null, period: AnalysisPeriod.OfYear(2025));
        var allTime = StatTabUrlState.ToQuery("overview", null, period: AnalysisPeriod.AllTime);

        // Assert
        year.Should().Be("?tab=overview&period=2025");
        allTime.Should().Be("?tab=overview");
    }

    [Fact]
    public void FromUri_ReadsThePeriod_AndFallsBackToAllTime()
    {
        // Act
        var range = StatTabUrlState.FromUri("https://localhost/dialogs/1/statistics?tab=text&sub=words&period=2025-08..2026-10");
        var broken = StatTabUrlState.FromUri("https://localhost/dialogs/1/statistics?tab=text&period=soon");
        var none = StatTabUrlState.FromUri("https://localhost/dialogs/1/statistics?tab=text");

        // Assert
        range.Period.Should().Be(AnalysisPeriod.OfMonths(new DateOnly(2025, 8, 1), new DateOnly(2026, 10, 1)));
        range.SubTabKey.Should().Be("words");
        broken.Period.Should().Be(AnalysisPeriod.AllTime);
        none.Period.Should().Be(AnalysisPeriod.AllTime);
    }

    [Fact]
    public void ProfileAndTabLinks_KeepThePagePeriod()
    {
        // Arrange
        var period = AnalysisPeriod.LastTwelveMonths;
        var profileLinks = new MemberProfileLinks("g", period, ["u1"], _ => { });
        var tabLinks = new StatTabLinks("g", Tabs, period);

        // Act & Assert
        profileLinks.UrlFor("u1").Should().Be("/dialogs/g/statistics?tab=members&sub=memberProfile&member=u1&period=12m");
        tabLinks.To("text", "questions")!.Url.Should().Be("/dialogs/g/statistics?tab=text&sub=questions&period=12m");
    }

    [Fact]
    public void MemberProfileLinks_AddressOnlyMembersTheProfileTabCanShow()
    {
        // Arrange
        var links = new MemberProfileLinks("g", AnalysisPeriod.AllTime, ["u1", "u2"], _ => { });

        // Act & Assert
        links.UrlFor("u2").Should().Be("/dialogs/g/statistics?tab=members&sub=memberProfile&member=u2");
        links.UrlFor("silent").Should().BeNull();
        links.UrlFor(null).Should().BeNull();
    }

    [Fact]
    public void DialogPage_CascadesProfileLinks_OnlyForAGroup()
    {
        // Arrange
        var group = Analyses.Group(6);
        var priv = Analyses.Private();

        // Act
        var groupLinks = BuildPage(group, string.Empty).GetProfileLinks(group);
        var privateLinks = BuildPage(priv, string.Empty).GetProfileLinks(priv);

        // Assert
        privateLinks.Should().BeNull();
        groupLinks.Should().NotBeNull();
        groupLinks!.UrlFor(group.Users[0].Id).Should().NotBeNull();
    }

    [Fact]
    public void DialogPage_OpensTheProfileOfTheMemberNamedInTheAddress()
    {
        // Arrange
        var group = Analyses.Group(6);
        var memberId = group.Users[2].Id;

        // Act
        var page = BuildPage(group, $"?tab=members&sub=memberProfile&member={memberId}");

        // Assert
        page.GetActiveSubTabKey("members").Should().Be("memberProfile");
        page.GetProfileMemberId().Should().Be(memberId);
    }

    [Fact]
    public void DialogPage_WritesTheMemberPickedOnTheProfileTabIntoTheAddress()
    {
        // Arrange
        var group = Analyses.Group(6);
        var memberId = group.Users[1].Id;
        var page = BuildPage(group, "?tab=members&sub=memberProfile");

        // Act
        page.GetProfileLinks(group)!.ReportPicked(memberId);

        // Assert
        page.TestNavigation.LastUri.Should().EndWith($"?tab=members&sub=memberProfile&member={memberId}");
        page.TestNavigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public void DialogPage_KeepsTheMemberOutOfOtherTabsAddresses_AndRestoresItOnTheProfileTab()
    {
        // Arrange
        var group = Analyses.Group(6);
        var memberId = group.Users[1].Id;
        var page = BuildPage(group, $"?tab=members&sub=memberProfile&member={memberId}");

        // Act
        page.ClickTab("highlights");
        var elsewhere = page.TestNavigation.LastUri;
        page.ClickTab("members");

        // Assert
        elsewhere.Should().EndWith("?tab=highlights");
        page.TestNavigation.LastUri.Should().EndWith($"?tab=members&sub=memberProfile&member={memberId}");
    }

    [Fact]
    public void DialogPage_OpensTheTabAndSubTabNamedInTheAddress()
    {
        // Arrange & Act
        var page = BuildPage(Analyses.Group(6), "?tab=members&sub=memberProfile");

        // Assert
        page.GetActiveTabKey().Should().Be("members");
        page.GetActiveSubTabKey("members").Should().Be("memberProfile");
    }

    [Fact]
    public void DialogPage_OpensOverview_WhenTheAddressNamesATabHiddenForThisChat()
    {
        // Arrange & Act
        var page = BuildPage(Analyses.Private(), "?tab=members&sub=memberProfile");

        // Assert
        page.GetActiveTabKey().Should().Be("overview");
    }

    [Fact]
    public void DialogPage_WritesTheClickedTabIntoTheAddress_WithoutAHistoryEntry()
    {
        // Arrange
        var page = BuildPage(Analyses.Private(), string.Empty);

        // Act
        page.ClickTab("text");

        // Assert
        page.TestNavigation.LastUri.Should().EndWith("/dialogs/p/statistics?tab=text&sub=wordsStats");
        page.TestNavigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public void DialogPage_ReopensTheSubTabTheUserLeft_WhenComingBackToItsParent()
    {
        // Arrange
        var page = BuildPage(Analyses.Private(), string.Empty);
        page.ClickTab("text");
        page.ClickSubTab("text", "questions");

        // Act
        page.ClickTab("media");
        page.ClickTab("text");

        // Assert
        page.GetActiveSubTabKey("text").Should().Be("questions");
        page.TestNavigation.LastUri.Should().EndWith("?tab=text&sub=questions");
    }

    [Fact]
    public void DialogPage_KeepsThePeriodInTheAddress_WhenATabIsClicked()
    {
        // Arrange
        var page = BuildPage(Analyses.Private(), "?tab=overview&period=2022");

        // Act
        page.ClickTab("text");

        // Assert
        page.GetPeriod().Should().Be(AnalysisPeriod.OfYear(2022));
        page.TestNavigation.LastUri.Should().EndWith("/dialogs/p/statistics?tab=text&sub=wordsStats&period=2022");
    }

    [Fact]
    public void DialogPage_DropsThePeriodFromTheAddress_WhenAllTimeIsPicked()
    {
        // Arrange
        var page = BuildPage(Analyses.Private(), "?tab=text&sub=questions&period=12m");

        // Act
        page.PickPeriod(AnalysisPeriod.AllTime);

        // Assert
        page.TestNavigation.LastUri.Should().EndWith("/dialogs/p/statistics?tab=text&sub=questions");
        page.TestNavigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public void DialogPage_DoesNotNavigate_WhenTheActiveTabIsReported()
    {
        // Arrange
        var page = BuildPage(Analyses.Private(), "?tab=text&sub=questions");

        // Act
        page.ClickTab("text");
        page.ClickSubTab("text", "questions");

        // Assert
        page.TestNavigation.LastUri.Should().BeNull();
    }

    [Fact]
    public void DialogPage_TellsItsTabsOfAClickedSubTab()
    {
        // Arrange
        var page = BuildPage(Analyses.Group(6), "?tab=members&sub=memberProfile");
        var flips = 0;
        page.GetTabFlips().Flipped += (_, _) => flips++;

        // Act
        page.ClickSubTab("members", "memberProfile");
        page.ClickSubTab("members", "membersRoster");

        // Assert
        flips.Should().Be(1);
    }

    private static StatTabDefinition Tab(string key, params StatTabDefinition[] children) =>
        new(key, key, default!, children.Length == 0 ? typeof(object) : null, children);

    private static TestPage BuildPage(DialogAnalysisResult stats, string query)
    {
        var dialogId = stats.TargetDialogId;
        var appState = new ScopedAppState();
        appState.Residency.PublishStatistics(dialogId, stats);

        var page = new TestPage();
        page.Open(appState, dialogId, new TestNavigationManager($"http://localhost/dialogs/{dialogId}/statistics{query}"));
        return page;
    }

    private sealed class TestPage : DialogStatsComponent
    {
        public TestNavigationManager TestNavigation { get; private set; } = default!;

        public void Open(ScopedAppState appState, string dialogId, TestNavigationManager navigation)
        {
            AppState = appState;
            DialogId = dialogId;
            Navigation = TestNavigation = navigation;
            OnParametersSet();
        }

        public string GetActiveTabKey() => ActiveTabKey;
        public AnalysisPeriod GetPeriod() => Period;
        public void PickPeriod(AnalysisPeriod period) => OnPeriodChanged(period);
        public string? GetProfileMemberId() => ProfileMemberId;
        public MemberProfileLinks? GetProfileLinks(DialogAnalysisResult statistics) => MemberProfileLinksFor(statistics);
        public string? GetActiveSubTabKey(string parentKey) => ActiveSubTabKey(ParentTab(parentKey));
        public void ClickTab(string key) => OnTabChanged(key);
        public void ClickSubTab(string parentKey, string key) => OnSubTabChanged(ParentTab(parentKey), key);
        public StatTabFlips GetTabFlips() => TabFlips;

        private StatTabDefinition ParentTab(string key) => VisibleStatTabs.First(tab => tab.Key == key);
    }
}
