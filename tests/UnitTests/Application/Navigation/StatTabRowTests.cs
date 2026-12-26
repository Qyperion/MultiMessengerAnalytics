using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs.DialogStatsFixture;

namespace MultiMessengerAnalytics.UnitTests.Application.Navigation;

public class StatTabRowTests
{
    private static readonly string[] PrivateRow =
        ["Overview", "Highlights", "Words", "Media", "Calls", "Reactions", "Time", "Over time", "Initiative", "Message search"];

    [Fact]
    public void EveryTabOfTheSimpleView_NamesATabOfTheTreeThatHoldsAView()
    {
        foreach (var pick in DialogStatTabs.SimpleView)
        {
            var tab = DialogStatTabs.All.SingleOrDefault(tab => tab.Key == pick.TabKey);
            tab.Should().NotBeNull(pick.TabKey);
            if (pick.SubTabKey is null)
                tab!.Children.Should().BeEmpty(pick.TabKey);
            else
                tab!.Children.Should().ContainSingle(child => child.Key == pick.SubTabKey, pick.SubTabKey);
        }
    }

    [Fact]
    public void PrivateChat_ShowsThePickedTabs_UnderTheRowsNames_InTheTreesOrder()
    {
        // Act
        var row = RowOf(BuildPrivate()).Items(DialogStatTabKeys.OverviewTabKey, null);

        // Assert
        row.Select(item => item.Title).Should().Equal(PrivateRow);
        row.Should().OnlyContain(item => !item.IsGuest);
        row.Single(item => item.Title == "Words").Should().BeEquivalentTo(new
        {
            TabKey = DialogStatTabKeys.TextTabKey,
            SubTabKey = DialogStatTabKeys.WordsTabKey,
            PaneKey = "text/wordsStats",
        });
        row.Single(item => item.Title == "Time").Icon.Should().Be(Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid.CalendarDay);
    }

    [Fact]
    public void Group_AddsMembersAndNetwork()
    {
        // Act
        var row = RowOf(BuildGroup()).Items(DialogStatTabKeys.OverviewTabKey, null);

        // Assert
        row.Select(item => item.Title).Should().Equal(
            "Overview", "Members", "Highlights", "Words", "Media", "Calls", "Reactions", "Time", "Over time", "Initiative", "Network",
            "Message search");
    }

    [Fact]
    public void SavedMessages_ABotAndAGroupWithoutReactions_LoseTheTabsTheyLoseInTheFullView()
    {
        // Act
        var saved = RowOf(BuildPrivate(dialogId: TestPeople.OwnerId), TestPeople.OwnerId);
        var bot = RowOf(BuildPrivate(counterpartIsBot: true));
        var withoutReactions = RowOf(BuildGroup(withCalls: false, withReactions: false));

        // Assert
        Titles(saved).Should().NotContain(["Calls", "Initiative"]);
        Titles(bot).Should().NotContain("Initiative");
        Titles(withoutReactions).Should().NotContain(["Reactions", "Calls"]);
    }

    [Fact]
    public void AnOpenTabOutsideTheSet_StandsInTheRowAsAGuest_InItsPlaceInTheTree()
    {
        // Act
        var row = RowOf(BuildPrivate()).Items(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.BalanceTabKey);

        // Assert
        row.Select(item => item.Title).Should().Equal(
            "Overview", "Highlights", "Words", "Media", "Calls", "Reactions", "Time", "Over time", "Initiative", "Balance", "Message search");
        row.Single(item => item.IsGuest).PaneKey.Should().Be("conversations/balance");
    }

    [Fact]
    public void AGuestWhoseNameAnotherTabHas_IsNamedWithItsGroup()
    {
        // Arrange
        var row = RowOf(BuildGroup());

        // Act
        var reactions = row.Items(DialogStatTabKeys.InteractionsTabKey, DialogStatTabKeys.ReactionInsightsTabKey);
        var trends = row.Items(DialogStatTabKeys.InfluenceTabKey, "influenceTrends");
        var ranking = row.Items(DialogStatTabKeys.InfluenceTabKey, DialogStatTabKeys.InfluenceRankingTabKey);

        // Assert
        reactions.Single(item => item.IsGuest).Title.Should().Be("Interactions › Reactions");
        reactions.Count(item => item.Title == "Reactions").Should().Be(1);
        trends.Single(item => item.IsGuest).Title.Should().Be("Influence › Trends");
        ranking.Single(item => item.IsGuest).Title.Should().Be("Ranking");
    }

    [Fact]
    public void AGroupAddressedWithoutASubTab_OpensTheTabTheSetPicksThere_OrItsFirst()
    {
        // Arrange
        var tabs = DialogStatTabs.VisibleFor(BuildGroup(), ownerUserId: null, showDebug: false);
        var row = new StatTabRow(tabs, DialogStatTabs.SimpleView);
        StatTabDefinition Tab(string key) => tabs.Single(tab => tab.Key == key);

        // Act & Assert
        row.SubTabKeyOf(Tab(DialogStatTabKeys.ConversationsTabKey), null).Should().Be(DialogStatTabKeys.InitiativeTabKey);
        row.SubTabKeyOf(Tab(DialogStatTabKeys.ConversationsTabKey), "unknown").Should().Be(DialogStatTabKeys.InitiativeTabKey);
        row.SubTabKeyOf(Tab(DialogStatTabKeys.ConversationsTabKey), DialogStatTabKeys.BalanceTabKey).Should().Be(DialogStatTabKeys.BalanceTabKey);
        row.SubTabKeyOf(Tab(DialogStatTabKeys.InfluenceTabKey), null).Should().Be(DialogStatTabKeys.InfluenceRankingTabKey);
        row.SubTabKeyOf(Tab(DialogStatTabKeys.OverviewTabKey), null).Should().BeNull();
    }

    [Fact]
    public void FlatPageTabs_ListTheRowWithTheTreesAddresses()
    {
        // Arrange
        var tabs = DialogStatTabs.VisibleFor(BuildPrivate(), ownerUserId: null, showDebug: false);
        var row = new StatTabRow(tabs, DialogStatTabs.SimpleView).Items(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.BalanceTabKey);
        var links = new StatTabLinks("p", tabs, MultiMessengerAnalytics.Application.Models.AnalysisPeriod.AllTime);

        // Act
        var pageTabs = PageTabLink.RowOf(row, links.UrlOf);

        // Assert
        pageTabs.Select(tab => tab.Title).Should().Equal(row.Select(item => item.Title));
        pageTabs.Should().OnlyContain(tab => tab.SubTabs.Count == 0);
        pageTabs.Single(tab => tab.Title == "Balance").Url
            .Should().Be(links.To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.BalanceTabKey)!.Url);
    }

    [Fact]
    public void APagesOwnNames_NameTheRowAndItsGuests()
    {
        // Arrange
        var row = new StatTabRow(SmallTree, [new("a"), new("group", "b")], tab => tab.Key.ToUpperInvariant());

        // Act
        var items = row.Items("group", "c");

        // Assert
        items.Select(item => item.Title).Should().Equal("A", "B", "C");
    }

    [Fact]
    public void ATreeThatNamesEveryGuestsGroup_NamesAGuestWithItsGroup_ThoughNoOtherTabHasItsName()
    {
        // Arrange
        var row = new StatTabRow(SmallTree, [new("a")], namesEveryGuestsGroup: true);

        // Act
        var subTabGuest = row.Items("group", "c").Single(item => item.IsGuest);
        var tabGuest = row.Items("d", null).Single(item => item.IsGuest);

        // Assert
        subTabGuest.Title.Should().Be("Group › Gamma");
        tabGuest.Title.Should().Be("Delta");
    }

    private static readonly IReadOnlyList<StatTabDefinition> SmallTree =
    [
        new("a", "Alpha", Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid.Calculator, typeof(object), []),
        new("group", "Group", Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid.Users, null,
        [
            new("b", "Beta", Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid.Clock, typeof(object), []),
            new("c", "Gamma", Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid.Bell, typeof(object), []),
        ]),
        new("d", "Delta", Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid.Trophy, typeof(object), []),
    ];

    private static StatTabRow RowOf(DialogAnalysisResult history, string? ownerUserId = null) =>
        new(DialogStatTabs.VisibleFor(history, ownerUserId, showDebug: false), DialogStatTabs.SimpleView);

    private static IEnumerable<string> Titles(StatTabRow row) =>
        row.Items(DialogStatTabKeys.OverviewTabKey, null).Select(item => item.Title);
}
