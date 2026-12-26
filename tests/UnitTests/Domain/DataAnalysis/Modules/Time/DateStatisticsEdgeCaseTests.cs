using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Time;

public class DateStatisticsEdgeCaseTests
{
    [Fact]
    public void DateStatistics_WithoutMessages_HasNoStreakAndNoSilence()
    {
        // Act
        var statistics = new DateStatistics(new MessagesCache([]), DayBoundary.Default);

        // Assert
        statistics.MaxPeriodWithMessages.Should().BeNull();
        statistics.MaxPeriodWithoutMessages.Should().BeNull();
        statistics.CurrentStreak.Should().BeNull();
        statistics.CurrentStreakDays.Should().Be(0);
    }

    [Fact]
    public void DateStatistics_AMessageEveryDay_HasNoSilence()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "test", Date = new DateTime(2024, 1, 30, 10, 0, 0) },
            new() { MessageId = "2", Text = "test", Date = new DateTime(2024, 1, 31, 10, 0, 0) },
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.MaxPeriodWithoutMessages.Should().BeNull();
        statistics.TopPeriodsWithoutMessages.Should().BeEmpty();
        statistics.CurrentStreak.Should().Be(statistics.MaxPeriodWithMessages);
    }

    [Fact]
    public void DateStatistics_MessagesAcrossMonthBoundary_ShouldDetectContinuousPeriod()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "test", Date = new DateTime(2024, 1, 30, 10, 0, 0) },
            new() { MessageId = "2", Text = "test", Date = new DateTime(2024, 1, 31, 10, 0, 0) },
            new() { MessageId = "3", Text = "test", Date = new DateTime(2024, 2, 1, 10, 0, 0) },
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.MaxPeriodWithMessages!.PeriodDuration.Should().Be(3);
    }

    [Fact]
    public void DateStatistics_MessagesAcrossYearBoundary_ShouldDetectContinuousPeriod()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "test", Date = new DateTime(2023, 12, 30, 10, 0, 0) },
            new() { MessageId = "2", Text = "test", Date = new DateTime(2023, 12, 31, 10, 0, 0) },
            new() { MessageId = "3", Text = "test", Date = new DateTime(2024, 1, 1, 10, 0, 0) },
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.MaxPeriodWithMessages!.PeriodDuration.Should().Be(3);
    }

    [Fact]
    public void DateStatistics_MessagesAcrossFebruaryMarchBoundary_ShouldDetectContinuousPeriod()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "test", Date = new DateTime(2023, 2, 27, 10, 0, 0) },
            new() { MessageId = "2", Text = "test", Date = new DateTime(2023, 2, 28, 10, 0, 0) },
            new() { MessageId = "3", Text = "test", Date = new DateTime(2023, 3, 1, 10, 0, 0) },
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.MaxPeriodWithMessages!.PeriodDuration.Should().Be(3);
    }

    [Fact]
    public void DateStatistics_NonConsecutiveDates_ShouldNotBeContinuousPeriod()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "test", Date = new DateTime(2024, 1, 15, 10, 0, 0) },
            new() { MessageId = "2", Text = "test", Date = new DateTime(2024, 1, 20, 10, 0, 0) },
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.MaxPeriodWithMessages!.PeriodDuration.Should().Be(1);
    }

    [Fact]
    public void DateStatistics_DifferentMonthsSameDayOfMonth_ShouldNotBeContinuous()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "test", Date = new DateTime(2024, 1, 15, 10, 0, 0) },
            new() { MessageId = "2", Text = "test", Date = new DateTime(2024, 2, 16, 10, 0, 0) },
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.MaxPeriodWithMessages!.PeriodDuration.Should().Be(1);
    }

    [Fact]
    public void DateStatistics_SingleMessage_ShouldCompleteWithoutInfiniteLoop()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "test", Date = new DateTime(2024, 1, 15, 10, 0, 0) },
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.MaxPeriodWithMessages!.PeriodDuration.Should().Be(1);
        statistics.DaysWithMessages.Should().Be(1);
    }

    [Fact]
    public void DateStatistics_AllMessagesSameDay_ShouldCompleteWithoutInfiniteLoop()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "test", Date = new DateTime(2024, 1, 15, 10, 0, 0) },
            new() { MessageId = "2", Text = "test", Date = new DateTime(2024, 1, 15, 11, 0, 0) },
            new() { MessageId = "3", Text = "test", Date = new DateTime(2024, 1, 15, 12, 0, 0) },
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.MaxPeriodWithMessages!.PeriodDuration.Should().Be(1);
        statistics.DaysWithMessages.Should().Be(1);
    }

    [Fact]
    public void DateStatistics_GapBeforeContinuousRun_ReturnsActualPeriod()
    {
        // Arrange
        var baseDate = new DateTime(2024, 6, 1, 10, 0, 0);
        var messages = new[]
        {
            new Message { MessageId = "1", Text = "x", Date = baseDate },
            new Message { MessageId = "2", Text = "x", Date = baseDate.AddDays(5) },
            new Message { MessageId = "3", Text = "x", Date = baseDate.AddDays(6) },
            new Message { MessageId = "4", Text = "x", Date = baseDate.AddDays(7) },
            new Message { MessageId = "5", Text = "x", Date = baseDate.AddDays(15) },
        };

        // Act
        var statistics = new DateStatistics(new MessagesCache(messages), DayBoundary.Default);

        // Assert
        statistics.MaxPeriodWithMessages!.StartOfPeriod.Date.Should().Be(baseDate.AddDays(5).Date);
        statistics.MaxPeriodWithMessages.EndOfPeriod.Date.Should().Be(baseDate.AddDays(7).Date);
    }
}
