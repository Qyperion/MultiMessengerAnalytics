using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class DayStartExampleTests
{
    private static readonly DateTime TuesdayEvening = new(2026, 10, 27, 18, 36, 0);

    [Fact]
    public void For_WithTheDefaultBoundary_PutsAMessagePastMidnightOnTheEveningBefore()
    {
        // Act
        var example = DayStartExample.For(new DayBoundary(4), TuesdayEvening);

        // Assert
        example.Moment.Should().Be(new DateTime(2026, 10, 28, 1, 30, 0));
        example.Day.Should().Be(new DateTime(2026, 10, 27));
        example.CountsTowardThePreviousDay.Should().BeTrue();
    }

    [Fact]
    public void For_BeforeTheBoundary_TakesTheNightAfterTheCurrentStatisticsDay()
    {
        // At 02:00 the statistics day is still Monday, so the example is the night into Tuesday.

        // Act
        var example = DayStartExample.For(new DayBoundary(4), new DateTime(2026, 10, 27, 2, 0, 0));

        // Assert
        example.Moment.Should().Be(new DateTime(2026, 10, 27, 1, 30, 0));
        example.Day.Should().Be(new DateTime(2026, 10, 26));
    }

    [Fact]
    public void For_WithABoundaryAtOne_StaysBeforeIt()
    {
        // Act
        var example = DayStartExample.For(new DayBoundary(1), TuesdayEvening);

        // Assert
        example.Moment.Should().Be(new DateTime(2026, 10, 28, 0, 30, 0));
        example.Day.Should().Be(new DateTime(2026, 10, 27));
    }

    [Fact]
    public void For_WithMidnight_KeepsTheMessageOnItsOwnDate()
    {
        // Act
        var example = DayStartExample.For(DayBoundary.Midnight, TuesdayEvening);

        // Assert
        example.Moment.Should().Be(new DateTime(2026, 10, 27, 23, 30, 0));
        example.Day.Should().Be(new DateTime(2026, 10, 27));
        example.CountsTowardThePreviousDay.Should().BeFalse();
    }
}
