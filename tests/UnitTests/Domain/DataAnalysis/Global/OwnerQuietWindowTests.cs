using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public sealed class OwnerQuietWindowTests
{
    private static readonly DateTime Thursday = new(2024, 2, 29);

    private static ChatSummaryOwnerDay Day(DateTime day, int firstMinute, int lastMinute) =>
        new() { Day = day, FirstMinute = firstMinute, LastMinute = lastMinute };

    private static ChatSummary ChatWith(string id, params ChatSummaryOwnerDay[] days) =>
        Summaries.Chat(id) with { OwnerDays = days };

    [Fact]
    public void Night_NeedsTwoDaysInARowBothWithTheOwnersMessages()
    {
        // Arrange
        var chat = ChatWith("a",
            Day(Thursday, 600, 1100),
            Day(Thursday.AddDays(1), 480, 1000),
            Day(Thursday.AddDays(3), 500, 900));

        // Act
        var window = new OwnerQuietWindow([chat]);

        // Assert
        window.AllTime!.NightsCount.Should().Be(1);
        window.AllTime.QuietFromMinute.Should().Be(1100);
        window.AllTime.WritesAgainMinute.Should().Be(480);
    }

    [Fact]
    public void DaysOfSeveralChats_Merge_TheEarliestFirstAndTheLatestLast()
    {
        // Arrange
        var first = ChatWith("a", Day(Thursday, 600, 1000), Day(Thursday.AddDays(1), 480, 700));
        var second = ChatWith("b", Day(Thursday, 500, 1100), Day(Thursday.AddDays(1), 420, 800));

        // Act
        var window = new OwnerQuietWindow([first, second]);

        // Assert
        window.AllTime!.NightsCount.Should().Be(1);
        window.AllTime.QuietFromMinute.Should().Be(1100);
        window.AllTime.WritesAgainMinute.Should().Be(420);
        window.AllTime.DurationMinutes.Should().Be(OwnerQuietWindow.MinutesPerDay - 1100 + 420);
    }

    [Fact]
    public void NightStartingOnFridayOrSaturday_IsAWeekendOne()
    {
        // Arrange
        var chat = ChatWith("a",
            Day(Thursday, 600, 1100),
            Day(Thursday.AddDays(1), 480, 1100),
            Day(Thursday.AddDays(2), 480, 1100),
            Day(Thursday.AddDays(3), 480, 1100),
            Day(Thursday.AddDays(4), 480, 1100));

        // Act
        var window = new OwnerQuietWindow([chat]);

        // Assert
        window.AllTime!.NightsCount.Should().Be(4);
        window.Weekdays!.NightsCount.Should().Be(2);
        window.Weekends!.NightsCount.Should().Be(2);
    }

    [Fact]
    public void Figures_AreMediansOfTheirOwn_SoTheLengthNeedNotSpanTheTwoTimes()
    {
        // Arrange — nights of (quiet from, writes again): (1170, 480), (1230, 420), (1200, 600).
        var chat = ChatWith("a",
            Day(Thursday.AddDays(-7), 600, 1170),
            Day(Thursday.AddDays(-6), 480, 1230),
            Day(Thursday.AddDays(-5), 420, 1200),
            Day(Thursday.AddDays(-4), 600, 900));

        // Act
        var window = new OwnerQuietWindow([chat]);

        // Assert
        var allTime = window.AllTime!;
        allTime.QuietFromMinute.Should().Be(1200);
        allTime.WritesAgainMinute.Should().Be(480);
        allTime.DurationMinutes.Should().Be(750);
        (OwnerQuietWindow.MinutesPerDay - allTime.QuietFromMinute + allTime.WritesAgainMinute).Should().Be(720);
    }

    [Fact]
    public void WeekendShift_ComesFromTheMidpoints()
    {
        // Arrange — Thursday's night 1140 → 420 has its midpoint at 1500, Friday's 1200 → 600 at 1620.
        var chat = ChatWith("a",
            Day(Thursday, 600, 1140),
            Day(Thursday.AddDays(1), 420, 1200),
            Day(Thursday.AddDays(2), 600, 900));

        // Act
        var window = new OwnerQuietWindow([chat]);

        // Assert
        window.Weekdays!.MidpointMinute.Should().Be(1500);
        window.Weekends!.MidpointMinute.Should().Be(1620);
        window.WeekendShiftMinutes.Should().Be(120);
    }

    [Fact]
    public void WeekendShift_NeedsBothKindsOfNights()
    {
        // Arrange
        var chat = ChatWith("a", Day(Thursday.AddDays(-3), 600, 1100), Day(Thursday.AddDays(-2), 480, 1000));

        // Act
        var window = new OwnerQuietWindow([chat]);

        // Assert
        window.Weekdays.Should().NotBeNull();
        window.Weekends.Should().BeNull();
        window.WeekendShiftMinutes.Should().BeNull();
    }

    [Fact]
    public void ByYear_GoesByTheYearOfTheNightsFirstDay()
    {
        // Arrange
        var newYearsEve = new DateTime(2023, 12, 31);
        var chat = ChatWith("a",
            Day(newYearsEve, 600, 1200),
            Day(newYearsEve.AddDays(1), 480, 1100),
            Day(newYearsEve.AddDays(2), 420, 900));

        // Act
        var window = new OwnerQuietWindow([chat]);

        // Assert
        window.ByYear.Select(year => (year.Year, year.Figures.NightsCount)).Should().Equal((2023, 1), (2024, 1));
        window.ByYear[0].Figures.QuietFromMinute.Should().Be(1200);
        window.ByYear[1].Figures.QuietFromMinute.Should().Be(1100);
    }

    [Fact]
    public void WithoutAnyNight_HasNoFigures()
    {
        // Arrange
        var chat = ChatWith("a", Day(Thursday, 600, 1100), Day(Thursday.AddDays(2), 480, 1000));

        // Act
        var apart = new OwnerQuietWindow([chat]);
        var empty = new OwnerQuietWindow([]);

        // Assert
        foreach (var window in new[] { apart, empty })
        {
            window.AllTime.Should().BeNull();
            window.Weekdays.Should().BeNull();
            window.Weekends.Should().BeNull();
            window.WeekendShiftMinutes.Should().BeNull();
            window.ByYear.Should().BeEmpty();
        }
    }
}
