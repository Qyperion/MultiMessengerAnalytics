using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class PeriodAvailabilityTests
{
    private static readonly DateOnly Today = new(2026, 10, 15);

    [Fact]
    public void Presets_AreAllTimeAndTheLastMonths_ThenOnlyYearsWithMessages_NewestFirst()
    {
        // Arrange
        var messages = MessagesOn(new DateTime(2018, 5, 1), new DateTime(2020, 2, 3), new DateTime(2022, 3, 14));

        // Act
        var availability = PeriodAvailability.Of(messages, Today, DayBoundary.Midnight);

        // Assert
        availability.Presets.Should().Equal(
            AnalysisPeriod.AllTime,
            AnalysisPeriod.LastTwelveMonths,
            AnalysisPeriod.LastThreeMonths,
            AnalysisPeriod.OfYear(2022),
            AnalysisPeriod.OfYear(2020),
            AnalysisPeriod.OfYear(2018));
    }

    [Fact]
    public void QuietChat_FlagsTheLastMonthsAsEmpty_AndKnowsItsLastMessage()
    {
        // Arrange
        var lastMessage = new DateTime(2022, 3, 14, 21, 30, 0);
        var messages = MessagesOn(new DateTime(2018, 5, 1), lastMessage);

        // Act
        var availability = PeriodAvailability.Of(messages, Today, DayBoundary.Midnight);

        // Assert
        availability.HasMessages(AnalysisPeriod.AllTime).Should().BeTrue();
        availability.HasMessages(AnalysisPeriod.LastTwelveMonths).Should().BeFalse();
        availability.HasMessages(AnalysisPeriod.LastThreeMonths).Should().BeFalse();
        availability.HasMessages(AnalysisPeriod.OfYear(2022)).Should().BeTrue();
        availability.HasMessages(AnalysisPeriod.OfYear(2021)).Should().BeFalse();
        availability.LastMessageDay.Should().Be(DateOnly.FromDateTime(lastMessage));
    }

    [Fact]
    public void LastMonths_ReachBackFromToday_ToTheirFirstDayOnly()
    {
        // Arrange
        var messages = MessagesOn(new DateTime(2025, 10, 16, 8, 0, 0), new DateTime(2026, 7, 15, 23, 0, 0));

        // Act
        var availability = PeriodAvailability.Of(messages, Today, DayBoundary.Midnight);

        // Assert
        availability.HasMessages(AnalysisPeriod.LastTwelveMonths).Should().BeTrue();
        availability.HasMessages(AnalysisPeriod.LastThreeMonths).Should().BeFalse();
    }

    [Fact]
    public void MonthRange_HasMessages_OnlyWhenAMessageFallsInsideIt()
    {
        // Arrange
        var messages = MessagesOn(new DateTime(2025, 8, 31, 23, 59, 0), new DateTime(2025, 12, 1));

        // Act
        var availability = PeriodAvailability.Of(messages, Today, DayBoundary.Midnight);

        // Assert
        availability.HasMessages(AnalysisPeriod.OfMonths(new DateOnly(2025, 9, 1), new DateOnly(2025, 11, 1))).Should().BeFalse();
        availability.HasMessages(AnalysisPeriod.OfMonths(new DateOnly(2025, 8, 1), new DateOnly(2025, 8, 1))).Should().BeTrue();
        availability.HasMessages(AnalysisPeriod.OfMonths(new DateOnly(2025, 12, 1), new DateOnly(2026, 2, 1))).Should().BeTrue();
    }

    [Fact]
    public void MessagesIn_CountsTheMessagesOfThePeriodDays()
    {
        // Arrange
        var messages = MessagesOn(
            new DateTime(2024, 12, 31, 23, 59, 0),
            new DateTime(2025, 1, 1, 0, 0, 0), new DateTime(2025, 1, 1, 12, 0, 0),
            new DateTime(2025, 12, 31, 23, 59, 0),
            new DateTime(2026, 9, 1, 8, 0, 0));

        // Act
        var availability = PeriodAvailability.Of(messages, Today, DayBoundary.Midnight);

        // Assert
        availability.MessagesCount.Should().Be(5);
        availability.MessagesIn(AnalysisPeriod.AllTime).Should().Be(5);
        availability.MessagesIn(AnalysisPeriod.OfYear(2025)).Should().Be(3);
        availability.MessagesIn(AnalysisPeriod.LastThreeMonths).Should().Be(1);
        availability.MessagesIn(AnalysisPeriod.OfMonths(new DateOnly(2025, 2, 1), new DateOnly(2025, 11, 1))).Should().Be(0);
    }

    [Fact]
    public void Months_RunFromTheFirstMessageMonthToTheCurrentOne_QuietMonthsIncluded()
    {
        // Arrange
        var messages = MessagesOn(new DateTime(2026, 6, 3), new DateTime(2026, 6, 20), new DateTime(2026, 8, 1));

        // Act
        var availability = PeriodAvailability.Of(messages, Today, DayBoundary.Midnight);

        // Assert
        availability.Months.Should().Equal(
            new MonthMessages(new DateOnly(2026, 6, 1), 2),
            new MonthMessages(new DateOnly(2026, 7, 1), 0),
            new MonthMessages(new DateOnly(2026, 8, 1), 1),
            new MonthMessages(new DateOnly(2026, 9, 1), 0),
            new MonthMessages(new DateOnly(2026, 10, 1), 0));
    }

    [Fact]
    public void Months_OfAChatSilentPastTheLastTwelveMonths_EndWithTheMonthOfItsLastMessage()
    {
        // Arrange — the last twelve months of 15 October 2026 start on 16 October 2025.
        var messages = MessagesOn(new DateTime(2025, 8, 3), new DateTime(2025, 10, 15, 22, 0, 0));

        // Act
        var availability = PeriodAvailability.Of(messages, Today, DayBoundary.Midnight);

        // Assert
        availability.HasMessages(AnalysisPeriod.LastTwelveMonths).Should().BeFalse();
        availability.Months.Select(month => month.Month).Should().Equal(
            new DateOnly(2025, 8, 1), new DateOnly(2025, 9, 1), new DateOnly(2025, 10, 1));
    }

    [Fact]
    public void Months_OfAChatWithAMessageInTheLastTwelveMonths_RunOnToTheCurrentMonth()
    {
        // Arrange
        var messages = MessagesOn(new DateTime(2025, 8, 3), new DateTime(2025, 10, 16, 9, 0, 0));

        // Act
        var availability = PeriodAvailability.Of(messages, Today, DayBoundary.Midnight);

        // Assert
        availability.HasMessages(AnalysisPeriod.LastTwelveMonths).Should().BeTrue();
        availability.Months[^1].Month.Should().Be(new DateOnly(2026, 10, 1));
    }

    [Fact]
    public void NewYearsNight_PastTheDayBoundary_BelongsToTheOldYear_InPeriodsAndTheTimeline()
    {
        // Arrange
        var messages = MessagesOn(new DateTime(2025, 6, 1, 12, 0, 0), new DateTime(2026, 1, 1, 2, 0, 0));

        // Act
        var availability = PeriodAvailability.Of(messages, Today, new DayBoundary(4));

        // Assert
        availability.Presets.Should().Equal(
            AnalysisPeriod.AllTime, AnalysisPeriod.LastTwelveMonths, AnalysisPeriod.LastThreeMonths, AnalysisPeriod.OfYear(2025));
        availability.MessagesIn(AnalysisPeriod.OfYear(2025)).Should().Be(2);
        availability.LastMessageDay.Should().Be(new DateOnly(2025, 12, 31));
        availability.Months.Should().Contain(new MonthMessages(new DateOnly(2025, 12, 1), 1));
        availability.Months.Should().Contain(new MonthMessages(new DateOnly(2026, 1, 1), 0));
        availability.Months.Sum(month => month.Messages).Should().Be(availability.MessagesCount);
    }

    [Fact]
    public void AMonthsBar_HoldsWhatItsSliceCounts_OnEitherSideOfTheMonthsEdge()
    {
        // Arrange — the small hours of 1 December and of 1 January belong to the day before.
        var messages = MessagesOn(
            new DateTime(2025, 12, 1, 2, 0, 0), new DateTime(2025, 12, 15, 12, 0, 0), new DateTime(2026, 1, 1, 3, 0, 0));

        // Act
        var availability = PeriodAvailability.Of(messages, Today, new DayBoundary(4));

        // Assert
        var months = availability.Months.ToDictionary(month => month.Month, month => month.Messages);
        months[new DateOnly(2025, 11, 1)].Should().Be(1);
        months[new DateOnly(2025, 12, 1)].Should().Be(2);
        months[new DateOnly(2026, 1, 1)].Should().Be(0);
        foreach (var (month, count) in months)
            availability.MessagesIn(AnalysisPeriod.OfMonths(month, month)).Should().Be(count);
        availability.MessagesIn(AnalysisPeriod.OfMonths(new DateOnly(2025, 11, 1), new DateOnly(2025, 12, 1))).Should().Be(3);
    }

    [Fact]
    public void LastMonths_PastTheDayBoundary_TakeTonight_AndLeaveOutTheNightBeforeTheirFirstDay()
    {
        // Arrange
        var messages = MessagesOn(new DateTime(2025, 10, 16, 2, 0, 0), new DateTime(2026, 10, 16, 1, 0, 0));

        // Act
        var availability = PeriodAvailability.Of(messages, Today, new DayBoundary(4));

        // Assert
        availability.MessagesIn(AnalysisPeriod.LastTwelveMonths).Should().Be(1);
    }

    [Fact]
    public void EmptyHistory_OffersNoYears_AndHasNoLastMessage()
    {
        // Act
        var availability = PeriodAvailability.Of([], Today, DayBoundary.Midnight);

        // Assert
        availability.Presets.Should().Equal(
            AnalysisPeriod.AllTime, AnalysisPeriod.LastTwelveMonths, AnalysisPeriod.LastThreeMonths);
        availability.HasMessages(AnalysisPeriod.AllTime).Should().BeFalse();
        availability.LastMessageDay.Should().BeNull();
        availability.Months.Should().BeEmpty();
    }

    [Fact]
    public void ServiceMessages_AreNoMessagesOfAPeriod_AsTheAnalysisCountsNone()
    {
        // Arrange
        var messages = MessagesOn(new DateTime(2021, 6, 1), new DateTime(2022, 3, 14));
        messages.Add(new Message { MessageId = "joined", Date = new DateTime(2020, 2, 3), ServiceAction = new MessageServiceAction() });
        messages.Add(new Message { MessageId = "renamed", Date = new DateTime(2022, 3, 15), ServiceAction = new MessageServiceAction() });

        // Act
        var availability = PeriodAvailability.Of(messages, Today, DayBoundary.Midnight);

        // Assert
        availability.MessagesCount.Should().Be(2);
        availability.HasMessages(AnalysisPeriod.OfYear(2020)).Should().BeFalse();
        availability.Months[0].Month.Should().Be(new DateOnly(2021, 6, 1));
        availability.LastMessageDay.Should().Be(new DateOnly(2022, 3, 14));
    }

    private static List<Message> MessagesOn(params DateTime[] dates) =>
        dates.Select((date, index) => new Message { MessageId = $"m{index}", FromId = "u", Date = date, Text = "hi" }).ToList();
}
