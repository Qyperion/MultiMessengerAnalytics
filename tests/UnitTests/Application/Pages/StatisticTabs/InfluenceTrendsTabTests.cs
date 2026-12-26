using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class InfluenceTrendsTabTests
{
    private const int GroupTopK = GroupPresentationContext.DefaultTopK;

    [Fact]
    public void Group_BuildsTopKEngagementSeries_WithColorsAndPoints()
    {
        // Arrange & Act
        var tab = new Tab(Analyses.Group(14, mentions: true));

        // Assert
        tab.HasData.Should().BeTrue();
        tab.Series.Should().NotBeEmpty();
        tab.Series.Should().HaveCountLessThanOrEqualTo(GroupTopK);
        tab.Series.Should().OnlyContain(series => series.Points.Count > 0);
        tab.Series.Should().OnlyContain(series => !string.IsNullOrEmpty(series.Color));
        tab.Series.Select(series => series.Points.Count).Distinct().Should().ContainSingle();
    }

    [Fact]
    public void Engagement_IsMeasuredFromZero() =>
        new Tab(Analyses.Group(14, mentions: true)).AxisStart.Should().Be(0);

    [Theory]
    [InlineData(4, false)]
    [InlineData(20, true)]
    public void Caption_SaysATailIsNotShown_OnlyWhereSomeoneIsLeftOut(int members, bool leavesMembersOut)
    {
        // Arrange & Act
        var tab = new Tab(Analyses.Group(members, mentions: true));

        // Assert
        if (leavesMembersOut)
            tab.Caption().Should().StartWith("Top members by").And.Contain("the quieter tail is not shown");
        else
            tab.Caption().Should().StartWith("Members by").And.Contain("everyone who received any is shown").And.NotContain("tail");
    }

    [Fact]
    public void Group_PastTheColorBudget_GivesEachDrawnMemberAColorOfTheirOwn_NeverTheOthersGray()
    {
        // Arrange
        const int topK = UserColorsPalette.TopColorCount + 3;
        var tab = new Tab(Analyses.Group(topK + 2, mentions: true), topK);

        // Act
        var colors = tab.Series.Select(series => series.Color).ToList();

        // Assert
        colors.Should().HaveCountGreaterThan(UserColorsPalette.TopColorCount);
        colors.Should().NotContain(UserColorsPalette.Others).And.OnlyHaveUniqueItems();
        colors.Should().Contain(UserColorsPalette.OutsideLegend[0]);
    }

    [Fact]
    public void Group_BreakdownRanksByReceivedEngagement_AndAddsOnlyTheBestPeriodToTheRanking()
    {
        // Arrange
        var tab = new Tab(Analyses.Group(14, mentions: true));

        // Act
        var breakdown = tab.Breakdown;

        // Assert
        breakdown.HasRows.Should().BeTrue();
        breakdown.ColumnTitles.Should().Equal("Best period");
        breakdown.NamedRows.Should().HaveCountLessThanOrEqualTo(GroupTopK);
        breakdown.NamedRows.Select(row => row.BarValue).Should().BeInDescendingOrder();
        breakdown.Rows.Select(row => row.Rank).Should().Equal(Enumerable.Range(1, breakdown.Rows.Count));
        breakdown.Rows.Should().OnlyContain(row => row.Cells.Count == breakdown.ColumnTitles.Count);
    }

    [Fact]
    public void GranularitySwitch_RecomputesSeries_WithoutThrowing()
    {
        // Arrange & Act
        var tab = new Tab(Analyses.Group(14, mentions: true));

        // Assert
        foreach (var grouping in Enum.GetValues<TrendPeriodGrouping>())
        {
            tab.UseGrouping(grouping);
            tab.Series.Should().OnlyContain(series => series.Points.Count > 0);
            tab.Breakdown.HasRows.Should().BeTrue();
        }
    }

    [Fact]
    public void RisingAndCooling_ShowTheMoversBetweenTheLastTwoPeriods()
    {
        // Alice climbs Jan(2) → Feb(20), Bob falls Jan(20) → Feb(2); the history starts on Jan 1, so both are whole.

        // Arrange
        var alice = new User { Id = "a", FirstName = "Alice" };
        var bob = new User { Id = "b", FirstName = "Bob" };
        var jan = new DateTime(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var feb = new DateTime(2024, 2, 10, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            Reacted("m1", "a", jan, 2),
            Reacted("m2", "b", jan, 20),
            Reacted("m3", "a", feb, 20),
            Reacted("m4", "b", feb, 2),
        };

        // Act
        var tab = new Tab(new DialogAnalysisResult("g", "Group", messages, [alice, bob],
            new StatisticsConfiguration(), DialogKind.Group));

        // Assert
        tab.HasMovers.Should().BeTrue();
        tab.Rising.Should().NotBeNull();
        tab.Rising!.UserId.Should().Be("a");
        tab.Rising.Delta.Should().Be(18);
        tab.Cooling.Should().NotBeNull();
        tab.Cooling!.UserId.Should().Be("b");
        tab.Cooling.Delta.Should().Be(-18);
        tab.Caption(tab.Rising).Should().Be("+18 engagement · Jan 2024 → Feb 2024");
    }

    [Fact]
    public void DegenerateGroup_HasNoData_AndEmptyProjections()
    {
        // Arrange & Act
        var tab = new Tab(Analyses.DegenerateGroup());

        // Assert
        tab.HasData.Should().BeFalse();
        tab.Series.Should().BeEmpty();
        tab.Breakdown.HasRows.Should().BeFalse();
        tab.HasMovers.Should().BeFalse();
    }

    private static Message Reacted(string id, string from, DateTime date, int reactionCount) =>
        TestMessages.Text(id, from, date, "hi", reactions: [new Reaction { Emoji = "👍", Count = reactionCount }]);

    private sealed class Tab : InfluenceTrendsTabComponent
    {
        public Tab(DialogAnalysisResult stats, int? groupTopMembers = null)
        {
            Statistics = stats;
            AppState = groupTopMembers is int topMembers
                ? new ScopedAppState { StatisticsSettings = new StatisticsSettings { GroupTopMembers = topMembers } }
                : new ScopedAppState();

            // The tests lay their messages out by month; a chat this small would open on a coarser step.
            SelectedGrouping = TrendPeriodGrouping.Month;
        }

        public new bool HasData => base.HasData;
        public object? AxisStart => EngagementChartOptions.Yaxis[0].Min;
        public IReadOnlyList<NamedTrendSeries> Series => EngagementSeries;
        public GroupBreakdown Breakdown => EngagementBreakdown;
        public new bool HasMovers => base.HasMovers;
        public new EngagementMover? Rising => base.Rising;
        public new EngagementMover? Cooling => base.Cooling;
        public string Caption() => ChartCaption;
        public string Caption(EngagementMover mover) => MoverCaption(mover);
        public void UseGrouping(TrendPeriodGrouping grouping) => SelectedGrouping = grouping;
    }
}
