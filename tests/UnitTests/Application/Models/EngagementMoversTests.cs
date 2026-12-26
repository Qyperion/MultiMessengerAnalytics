using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class EngagementMoversTests
{
    private static readonly DateTime FirstMonth = new(2024, 1, 1);

    [Fact]
    public void MovesEarlyInTheHistory_GiveNoMovers_WhenTheLastTwoPeriodsAreQuiet()
    {
        // Arrange
        var series = new[]
        {
            Member("a", 2, 30, 0, 0, 0, 0),
            Member("b", 30, 2, 0, 0, 0, 0),
        };

        // Act
        var movers = EngagementMovers.Of(series, TrendPeriodGrouping.Month, CoveredMonths(6));

        // Assert
        movers.Should().Be(EngagementMovers.None);
    }

    [Theory]
    [InlineData(10, 14)]
    [InlineData(20, 29)]
    [InlineData(29, 20)]
    public void AMoveUnderTheThreshold_GivesNoMover(int previous, int latest)
    {
        // Arrange
        var series = new[] { Member("a", 5, previous, latest) };

        // Act
        var movers = EngagementMovers.Of(series, TrendPeriodGrouping.Month, CoveredMonths(3));

        // Assert
        movers.Should().Be(EngagementMovers.None);
    }

    [Fact]
    public void MovesBetweenTheLastTwoPeriods_GiveTheLargestRiseAndFall()
    {
        // Arrange
        var series = new[]
        {
            Member("a", 3, 10, 15),
            Member("b", 3, 10, 22),
            Member("c", 3, 20, 10),
            Member("d", 3, 12, 0),
        };

        // Act
        var movers = EngagementMovers.Of(series, TrendPeriodGrouping.Month, CoveredMonths(3));

        // Assert
        movers.Rising.Should().Be(new EngagementMover("b", "Member b", 10, 22, FirstMonth.AddMonths(1), FirstMonth.AddMonths(2)));
        movers.Cooling.Should().Be(new EngagementMover("d", "Member d", 12, 0, FirstMonth.AddMonths(1), FirstMonth.AddMonths(2)));
    }

    [Fact]
    public void APeriodStillGoingOn_IsSkipped_ForTheTwoBeforeIt()
    {
        // Arrange
        var series = new[] { Member("a", 2, 12, 0) };
        var covered = new CoveredDays(FirstMonth, FirstMonth.AddMonths(2).AddDays(10));

        // Act
        var movers = EngagementMovers.Of(series, TrendPeriodGrouping.Month, covered);

        // Assert
        movers.Cooling.Should().BeNull();
        movers.Rising.Should().NotBeNull();
        movers.Rising!.Delta.Should().Be(10);
        movers.Rising.LatestStart.Should().Be(FirstMonth.AddMonths(1));
    }

    [Fact]
    public void TwoPeriodsStillGoingOn_AreBothSkipped()
    {
        // Arrange — the last message falls in the small hours of 1 April: the clock opens April, the statistics day is
        // still 31 March.
        var series = new[] { Member("a", 2, 12, 0, 5) };
        var covered = new CoveredDays(FirstMonth, FirstMonth.AddMonths(2).AddDays(30));

        // Act
        var movers = EngagementMovers.Of(series, TrendPeriodGrouping.Month, covered);

        // Assert
        movers.Cooling.Should().BeNull();
        movers.Rising.Should().Be(new EngagementMover("a", "Member a", 2, 12, FirstMonth, FirstMonth.AddMonths(1)));
    }

    [Fact]
    public void AFirstPeriodTheHistoryBeganPartwayThrough_IsNotCompared()
    {
        // Arrange
        var series = new[] { Member("a", 2, 20) };
        var covered = new CoveredDays(FirstMonth.AddDays(20), FirstMonth.AddMonths(2));

        // Act
        var movers = EngagementMovers.Of(series, TrendPeriodGrouping.Month, covered);

        // Assert
        movers.Should().Be(EngagementMovers.None);
    }

    [Fact]
    public void AMemberUnderTheEngagementFloor_IsNotACandidate()
    {
        // Arrange
        var series = new[] { Member("a", 0, 0, 9) };

        // Act
        var movers = EngagementMovers.Of(series, TrendPeriodGrouping.Month, CoveredMonths(3));

        // Assert
        movers.Should().Be(EngagementMovers.None);
    }

    [Fact]
    public void AMemberStartingFromNothing_Rises()
    {
        // Arrange
        var series = new[] { Member("a", 6, 0, 7) };

        // Act
        var movers = EngagementMovers.Of(series, TrendPeriodGrouping.Month, CoveredMonths(3));

        // Assert
        movers.Rising.Should().NotBeNull();
        movers.Rising!.Delta.Should().Be(7);
    }

    [Fact]
    public void ASinglePeriod_GivesNoMovers()
    {
        // Arrange
        var series = new[] { Member("a", 40) };

        // Act
        var movers = EngagementMovers.Of(series, TrendPeriodGrouping.Month, CoveredMonths(1));

        // Assert
        movers.Should().Be(EngagementMovers.None);
    }

    private static CoveredDays CoveredMonths(int count) => new(FirstMonth, FirstMonth.AddMonths(count));

    private static InfluenceTrendSeries Member(string id, params int[] engagementPerMonth) =>
        new(id, $"Member {id}", engagementPerMonth
            .Select((engagement, index) => new InfluenceTrendPoint
            {
                PeriodStart = FirstMonth.AddMonths(index),
                ReactionsReceived = engagement,
            })
            .ToList());
}
