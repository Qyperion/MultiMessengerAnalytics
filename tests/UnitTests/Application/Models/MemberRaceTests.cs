using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class MemberRaceTests
{
    private const int BusyGroupMessages = 50;

    [Fact]
    public void Of_AStepPerPeriod_CarriesTheRunningTotals()
    {
        // Act
        var race = MemberRace.Of(
            ["Jan", "Feb", "Mar"],
            [100, 100, 100],
            [Member("Ann", 60, 10, 0), Member("Bob", 40, 90, 100)],
            BusyGroupMessages);

        // Assert
        race.Steps.Should().Equal("Jan", "Feb", "Mar");
        race.EndsWithQuietTail.Should().BeFalse();
        race.CanPlay.Should().BeTrue();
        TotalsOf(race, "Ann").Should().Equal(60, 70, 70);
        TotalsOf(race, "Bob").Should().Equal(40, 130, 230);
    }

    [Fact]
    public void Of_TheQuietTailAfterTheLastBusyPeriod_IsOneLastStepWithTheFinalTotals()
    {
        // Act
        var race = MemberRace.Of(
            ["Jan", "Feb", "Mar", "Apr", "May", "Jun"],
            [100, 80, 3, 0, 2, 0],
            [Member("Ann", 60, 50, 3, 0, 1, 0), Member("Bob", 40, 30, 0, 0, 1, 0)],
            BusyGroupMessages);

        // Assert
        race.Steps.Should().Equal("Jan", "Feb", "May");
        race.EndsWithQuietTail.Should().BeTrue();
        TotalsOf(race, "Ann").Should().Equal(60, 110, 114);
        TotalsOf(race, "Bob").Should().Equal(40, 70, 71);
    }

    [Fact]
    public void Of_AQuietStretchBetweenBusyPeriods_StillPlays()
    {
        // Act
        var race = MemberRace.Of(["Jan", "Feb", "Mar"], [100, 4, 100], [Member("Ann", 100, 4, 100)], BusyGroupMessages);

        // Assert
        race.Steps.Should().Equal("Jan", "Feb", "Mar");
        race.EndsWithQuietTail.Should().BeFalse();
    }

    [Fact]
    public void Of_ASinglePeriodAfterTheLastBusyOne_IsItsOwnStep_NotATail()
    {
        // Act
        var race = MemberRace.Of(["Jan", "Feb"], [100, 4], [Member("Ann", 100, 4)], BusyGroupMessages);

        // Assert
        race.Steps.Should().Equal("Jan", "Feb");
        race.EndsWithQuietTail.Should().BeFalse();
    }

    [Fact]
    public void Of_WithoutAnyBusyPeriod_RunsFromTheFirstMessageToTheLast()
    {
        // Act
        var race = MemberRace.Of(["Jan", "Feb", "Mar", "Apr"], [0, 5, 0, 7], [Member("Ann", 0, 5, 0, 7)], BusyGroupMessages);

        // Assert
        race.Steps.Should().Equal("Feb", "Mar", "Apr");
        race.EndsWithQuietTail.Should().BeFalse();
        TotalsOf(race, "Ann").Should().Equal(5, 5, 12);
    }

    [Fact]
    public void Of_AHistoryWithinOnePeriod_CannotPlay()
    {
        // Act
        var race = MemberRace.Of(["2024"], [500], [Member("Ann", 300), Member("Bob", 200)], BusyGroupMessages);

        // Assert
        race.Steps.Should().Equal("2024");
        race.CanPlay.Should().BeFalse();
    }

    [Fact]
    public void Of_WithoutMessagesOfTheShownMembers_IsEmpty()
    {
        // Act
        var race = MemberRace.Of(["Jan"], [10], [Member("Ann", 0)], BusyGroupMessages);

        // Assert
        race.Should().BeSameAs(MemberRace.Empty);
        race.CanPlay.Should().BeFalse();
    }

    private static PeriodMessages Member(string name, params decimal[] messages) => new(name, "#1890ff", messages);

    private static IEnumerable<long> TotalsOf(MemberRace race, string name) =>
        race.Runners.Single(runner => runner.Name == name).Totals;
}
