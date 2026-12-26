using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class PeriodRanksTests
{
    private const int MinGroupMessages = 50;

    [Fact]
    public void Of_RanksTheMembersOfEachPeriod_BusiestFirst()
    {
        // Act
        var ranks = PeriodRanks.Of(
            ["Jan", "Feb"],
            [100, 100],
            [Member("Ann", 60, 10), Member("Bob", 30, 70), Member("Cy", 10, 20)],
            MinGroupMessages);

        // Assert
        ranks.Periods.Should().Equal("Jan", "Feb");
        ranks.Depth.Should().Be(3);
        PlacesOf(ranks, "Ann").Should().Equal(1, 3);
        PlacesOf(ranks, "Bob").Should().Equal(2, 1);
        PlacesOf(ranks, "Cy").Should().Equal(3, 2);
        ranks.Lines[0].Places[0].Should().Be(new PeriodRankPlace(1, 60));
    }

    [Fact]
    public void Of_EqualCounts_KeepTheOrderOfTheMembers()
    {
        // Act
        var ranks = PeriodRanks.Of(["Jan"], [90], [Member("Ann", 30), Member("Bob", 30), Member("Cy", 30)], MinGroupMessages);

        // Assert
        PlacesOf(ranks, "Ann").Should().Equal(1);
        PlacesOf(ranks, "Bob").Should().Equal(2);
        PlacesOf(ranks, "Cy").Should().Equal(3);
    }

    [Fact]
    public void Of_AMemberWithoutMessagesInAPeriod_HasNoPlaceThere_AndTakesNoPlaceFromOthers()
    {
        // Act
        var ranks = PeriodRanks.Of(["Jan", "Feb"], [100, 100], [Member("Ann", 60, 0), Member("Bob", 40, 100)], MinGroupMessages);

        // Assert
        PlacesOf(ranks, "Ann").Should().Equal(1, null);
        PlacesOf(ranks, "Bob").Should().Equal(2, 1);
    }

    [Fact]
    public void Of_QuietPeriodsAtTheEnds_AreCutOff_AndOnesInBetween_AreARunWithoutPlaces()
    {
        // Act
        var ranks = PeriodRanks.Of(
            ["Jan", "Feb", "Mar", "Apr", "May", "Jun"],
            [10, 80, 5, 49, 60, 3],
            [Member("Ann", 6, 50, 5, 30, 20, 3), Member("Bob", 4, 30, 0, 19, 40, 0)],
            MinGroupMessages);

        // Assert
        ranks.Periods.Should().Equal("Feb", "Mar", "Apr", "May");
        ranks.QuietRuns.Should().Equal((1, 2));
        PlacesOf(ranks, "Ann").Should().Equal(1, null, null, 2);
        PlacesOf(ranks, "Bob").Should().Equal(2, null, null, 1);
    }

    [Fact]
    public void Of_CountsTheWholeGroupAgainstTheThreshold_NotOnlyTheShownMembers()
    {
        // Act
        var ranks = PeriodRanks.Of(["Jan"], [60], [Member("Ann", 20), Member("Bob", 10)], MinGroupMessages);

        // Assert
        ranks.HasPlaces.Should().BeTrue();
        PlacesOf(ranks, "Ann").Should().Equal(1);
    }

    [Fact]
    public void Of_AMemberWithoutAnyPlace_HasNoLine()
    {
        // Act
        var ranks = PeriodRanks.Of(["Jan", "Feb"], [100, 10], [Member("Ann", 100, 0), Member("Bob", 0, 10)], MinGroupMessages);

        // Assert
        ranks.Lines.Select(line => line.Name).Should().Equal("Ann");
        ranks.Periods.Should().Equal("Jan");
    }

    [Fact]
    public void Of_NoPeriodReachesTheThreshold_IsEmpty()
    {
        // Act
        var ranks = PeriodRanks.Of(["Jan", "Feb"], [49, 0], [Member("Ann", 49, 0)], MinGroupMessages);

        // Assert
        ranks.HasPlaces.Should().BeFalse();
        ranks.Periods.Should().BeEmpty();
    }

    private static PeriodMessages Member(string name, params decimal[] messages) => new(name, "#1890ff", messages);

    private static IEnumerable<int?> PlacesOf(PeriodRanks ranks, string name) =>
        ranks.Lines.Single(line => line.Name == name).Places.Select(place => place?.Rank);
}
