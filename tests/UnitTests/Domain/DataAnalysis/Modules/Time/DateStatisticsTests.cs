using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Time;

public class DateStatisticsTests
{
    [Theory]
    [MemberData(nameof(MessagesDataGenerator.GetForwardedMessages), MemberType = typeof(MessagesDataGenerator))]
    [MemberData(nameof(MessagesDataGenerator.GetMessagesWithEmptyText), MemberType = typeof(MessagesDataGenerator))]
    [MemberData(nameof(MessagesDataGenerator.GetMessagesWithNullText), MemberType = typeof(MessagesDataGenerator))]
    public void DateStatistics_MessagesWithoutOwnText_ShouldCalculateDateRangeCorrectly(IReadOnlyCollection<Message> messages)
    {
        // Arrange & Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.FirstMessageDate.Should().BeBefore(statistics.LastMessageDate.AddSeconds(1));
        statistics.CommunicationDuration.Should().BeGreaterThan(0);
        statistics.DaysWithMessages.Should().BeGreaterThan(0);
    }

    [Theory]
    [MemberData(nameof(MessagesDataGenerator.GetRandomMessages), MemberType = typeof(MessagesDataGenerator))]
    public void DateStatistics_RandomMessages_ShouldCalculateValidStatistics(IReadOnlyCollection<Message> messages)
    {
        // Arrange & Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.FirstMessageDate.Should().BeBefore(statistics.LastMessageDate.AddSeconds(1));
        statistics.CommunicationDuration.Should().BeGreaterThan(0);
        statistics.DaysWithMessages.Should().BeGreaterThan(0);
        statistics.AvgMessageCountPerDay.Should().BeGreaterThan(0);
        (statistics.DaysWithMessages + statistics.DaysWithoutMessages).Should().Be(statistics.CommunicationDuration);
    }

    [Fact]
    public void CurrentStreak_LastDayActive_ShouldStartFromContinuousRange()
    {
        // Arrange — days 1, 2, 3, then gap, then 10, 11, 12 → current streak = 3 days.
        var anchor = new DateTime(2025, 6, 1);
        var messages = new[]
        {
            CreateMessageOn(anchor),
            CreateMessageOn(anchor.AddDays(1)),
            CreateMessageOn(anchor.AddDays(2)),
            CreateMessageOn(anchor.AddDays(9)),
            CreateMessageOn(anchor.AddDays(10)),
            CreateMessageOn(anchor.AddDays(11)),
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.CurrentStreakDays.Should().Be(3);
        statistics.CurrentStreak!.StartOfPeriod.Should().Be(anchor.AddDays(9));
        statistics.CurrentStreak.EndOfPeriod.Should().Be(anchor.AddDays(11));
    }

    [Fact]
    public void CurrentStreak_GapBeforeLastDay_ShouldBeOneDay()
    {
        // Arrange
        var anchor = new DateTime(2025, 6, 1);
        var messages = new[]
        {
            CreateMessageOn(anchor),
            CreateMessageOn(anchor.AddDays(10)),
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.CurrentStreakDays.Should().Be(1);
        statistics.CurrentStreak!.StartOfPeriod.Should().Be(anchor.AddDays(10));
    }

    [Fact]
    public void CurrentStreak_NoMessages_ShouldBeEmpty()
    {
        // Arrange & Act
        var statistics = new DateStatistics(new MessagesCache(Array.Empty<Message>()), DayBoundary.Default);

        // Assert
        statistics.CurrentStreakDays.Should().Be(0);
    }

    [Fact]
    public void CurrentStreak_AllConsecutiveDays_ShouldEqualTotalDays()
    {
        // Arrange
        var anchor = new DateTime(2025, 6, 1);
        var messages = Enumerable.Range(0, 7)
            .Select(i => CreateMessageOn(anchor.AddDays(i)))
            .ToArray();

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.CurrentStreakDays.Should().Be(7);
        statistics.CurrentStreak!.StartOfPeriod.Should().Be(anchor);
        statistics.CurrentStreak.EndOfPeriod.Should().Be(anchor.AddDays(6));
    }

    [Fact]
    public void MessagePastMidnight_AfterAnEveningTalk_AddsNoDay()
    {
        // Arrange
        var evening = new DateTime(2025, 6, 15, 20, 0, 0);
        var messages = new[]
        {
            CreateMessageAt(evening),
            CreateMessageAt(evening.AddHours(3)),
            CreateMessageAt(evening.AddHours(5)),
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), dayBoundary: DayBoundary.Default);

        // Assert
        statistics.DaysWithMessages.Should().Be(1);
        statistics.CommunicationDuration.Should().Be(1);
        statistics.MaxPeriodWithMessages!.PeriodDuration.Should().Be(1);
        statistics.CurrentStreak!.StartOfPeriod.Should().Be(evening.Date);
    }

    [Fact]
    public void NightBeforeTheBoundary_BelongsToThePreviousDay_SoTheStreakHasNoSilence()
    {
        // Arrange
        var messages = new[]
        {
            CreateMessageAt(new DateTime(2025, 6, 15, 23, 0, 0)),
            CreateMessageAt(new DateTime(2025, 6, 17, 2, 0, 0)),
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), dayBoundary: DayBoundary.Default);

        // Assert
        statistics.DaysWithMessages.Should().Be(2);
        statistics.DaysWithoutMessages.Should().Be(0);
        statistics.MaxPeriodWithMessages.Should().Be(new TimePeriod(new DateTime(2025, 6, 15), new DateTime(2025, 6, 16)));
    }

    [Fact]
    public void NightBeforeTheBoundary_AtMidnight_KeepsItsCalendarDay()
    {
        // Arrange
        var messages = new[]
        {
            CreateMessageAt(new DateTime(2025, 6, 15, 23, 0, 0)),
            CreateMessageAt(new DateTime(2025, 6, 17, 2, 0, 0)),
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), dayBoundary: DayBoundary.Midnight);

        // Assert
        statistics.DaysWithMessages.Should().Be(2);
        statistics.DaysWithoutMessages.Should().Be(1);
        statistics.MaxPeriodWithoutMessages.Should().Be(new TimePeriod(new DateTime(2025, 6, 16), new DateTime(2025, 6, 16)));
        statistics.MaxPeriodWithMessages!.PeriodDuration.Should().Be(1);
    }

    [Fact]
    public void FirstAndLastMessageDays_FollowTheBoundary_WhileTheMomentsKeepTheClock()
    {
        // Arrange
        var first = new DateTime(2018, 1, 1, 3, 0, 0);
        var last = new DateTime(2019, 1, 1, 2, 0, 0);

        // Act
        var statistics = new DateStatistics(
            new MessagesCache([CreateMessageAt(first), CreateMessageAt(last)]), dayBoundary: DayBoundary.Default);

        // Assert
        statistics.FirstMessageDate.Should().Be(first);
        statistics.LastMessageDate.Should().Be(last);
        statistics.FirstMessageDay.Should().Be(new DateTime(2017, 12, 31));
        statistics.LastMessageDay.Should().Be(new DateTime(2018, 12, 31));
    }

    // Midday keeps the fixtures clear of the day boundary.
    private static Message CreateMessageOn(DateTime day) => CreateMessageAt(day.AddHours(12));

    private static Message CreateMessageAt(DateTime moment)
    {
        return new Message
        {
            MessageId = Guid.NewGuid().ToString(),
            Text = "x",
            Date = moment,
        };
    }
}
