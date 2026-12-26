using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class SessionInitiativeTests
{
    private const int GroupTopK = GroupPresentationContext.DefaultTopK;

    [Fact]
    public void Group_RanksInitiatorsBusiestFirst_AndFoldsTheTailIntoOneOthersEntry()
    {
        // Arrange
        var stats = Analyses.Group(24);
        var initiators = stats.InitiativeStatistics.UsersResults.Where(r => r.InitiativesCount > 0).ToList();
        initiators.Should().HaveCountGreaterThan(GroupTopK, "the fixture must overflow the top-K for the fold to show");

        // Act
        var models = new TestTab(stats).Initiatives;

        // Assert
        var named = models.Take(GroupTopK).ToList();
        named.Should().OnlyContain(model => model.UserId != null);
        named.Select(model => model.InitiativesCount).Should().BeInDescendingOrder();

        var others = models.Should().HaveCount(GroupTopK + 1).And.Subject.Last();
        others.UserId.Should().BeNull();
        others.Username.Should().Be($"Others ({initiators.Count - GroupTopK})");
        others.Color.Should().Be(UserColorsPalette.Others);
        others.InitiativesCount.Should().Be(stats.InitiativeStatistics.TotalInitiatives - named.Sum(model => model.InitiativesCount));
        others.PercentageText.Should().Be(NumberFormat.PercentValue(
            100.0 * others.InitiativesCount / stats.InitiativeStatistics.TotalInitiatives));
    }

    [Fact]
    public void Private_KeepsEveryInitiatorInMemberOrder_WithoutOthers()
    {
        // Arrange
        var stats = Analyses.Private();
        var memberOrder = stats.UsersStatistics.Where(user => user.User is not null).Select(user => user.MemberId).ToList();

        // Act
        var models = new TestTab(stats).Initiatives;

        // Assert
        models.Should().OnlyContain(model => model.UserId != null);
        models.Select(model => memberOrder.IndexOf(model.UserId!)).Should().BeInAscendingOrder();
    }

    [Fact]
    public void InitiativeOverTime_IsALinkToTrendsRelationship_WhereThePageShowsIt()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var linked = new TestTab(stats) { TabLinks = LinksOf(stats) };
        var outsideThePage = new TestTab(stats);

        // Assert
        linked.HasTrend.Should().BeTrue();
        linked.TrendLink.Should().NotBeNull();
        linked.TrendLink!.Path.Should().Be("Trends → Relationship");
        outsideThePage.TrendLink.Should().BeNull();
    }

    [Fact]
    public void InitiativeOverTime_NeedsInitiativesInTwoMonths()
    {
        // Arrange — one month of initiatives has no trend to point at.
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", new DateTime(2024, 1, 10, 9, 0, 0)),
            TestMessages.Text("2", "u2", new DateTime(2024, 1, 10, 9, 5, 0)),
        ];
        var stats = Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob());

        // Act & Assert
        new TestTab(stats) { TabLinks = LinksOf(stats) }.HasTrend.Should().BeFalse();
    }

    [Fact]
    public void InitiativeDonut_TakesItsColorsFromTheShownInitiators_WhenTheParametersArrive()
    {
        // Arrange
        var tab = new TestTab(Analyses.Group(24));
        _ = tab.Initiatives;
        var colorsAfterARead = tab.DonutColors;

        // Act
        tab.Show();

        // Assert
        colorsAfterARead.Should().BeSameAs(tab.DonutColorsAtStart, "reading the initiators must leave the options be");
        tab.DonutColors.Should().Equal(tab.Initiatives.Select(model => model.Color));
    }

    private static StatTabLinks LinksOf(DialogAnalysisResult statistics) =>
        new(statistics.TargetDialogId, DialogStatTabs.VisibleFor(statistics, ownerUserId: null, showDebug: false), AnalysisPeriod.AllTime);

    private sealed class TestTab : InitiativeTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
            DonutColorsAtStart = InitiativeChartOptions.Colors;
        }

        public List<string>? DonutColorsAtStart { get; }

        public List<string>? DonutColors => InitiativeChartOptions.Colors;

        public void Show() => OnParametersSet();

        public IReadOnlyList<InitiativeViewModel> Initiatives => InitiativeViewModels;

        public bool HasTrend => HasInitiativeTrend;

        public StatTabLink? TrendLink => InitiativeTrendLink;
    }
}
