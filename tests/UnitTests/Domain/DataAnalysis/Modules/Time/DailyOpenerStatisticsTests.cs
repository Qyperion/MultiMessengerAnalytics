using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Time;

public class DailyOpenerStatisticsTests
{
    private static readonly DateTime Day1 = new(2024, 1, 15);
    private static readonly DateTime Day2 = new(2024, 1, 16);
    private static readonly DateTime Day3 = new(2024, 1, 17);

    [Fact]
    public void DailyOpenerStatistics_EmptyMessages_ShouldHaveZeroDays()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new DailyOpenerStatistics(messages, TestUsers.AliceAndBob(), DayBoundary.Default);

        // Assert
        statistics.TotalDays.Should().Be(0);
        statistics.UsersResults.Should().BeEmpty();
        statistics.FirstMessageHourDistribution.Should().HaveCount(24);
        statistics.LastMessageHourDistribution.Should().HaveCount(24);
        statistics.FirstMessageHourDistribution.Should().OnlyContain(c => c == 0);
        statistics.LastMessageHourDistribution.Should().OnlyContain(c => c == 0);
    }

    [Fact]
    public void DailyOpenerStatistics_SingleMessage_OpenerEqualsCloser()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = Day1.AddHours(10) }
        };

        // Act
        var statistics = new DailyOpenerStatistics(messages, TestUsers.AliceAndBob(), DayBoundary.Default);

        // Assert
        statistics.TotalDays.Should().Be(1);

        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        u1.DaysOpened.Should().Be(1);
        u1.DaysClosed.Should().Be(1);
        u1.OpenerPercentage.Should().Be(100);
        u1.CloserPercentage.Should().Be(100);
        u1.AverageFirstMessageTime.Should().Be(TimeSpan.FromHours(10));
        u1.AverageLastMessageTime.Should().Be(TimeSpan.FromHours(10));

        var u2 = statistics.UsersResults.Single(r => r.UserId == "u2");
        u2.DaysOpened.Should().Be(0);
        u2.DaysClosed.Should().Be(0);

        statistics.FirstMessageHourDistribution[10].Should().Be(1);
        statistics.LastMessageHourDistribution[10].Should().Be(1);
    }

    [Fact]
    public void DailyOpenerStatistics_ThreeDays_DistinctOpenersAndClosers()
    {
        // Arrange — Day 1: u1 opens, u2 closes. Day 2: u2 opens, u1 closes. Day 3: u1 only.
        var messages = new List<Message>
        {
            new() { MessageId = "d1a", FromId = "u1", Date = Day1.AddHours(8) },
            new() { MessageId = "d1b", FromId = "u2", Date = Day1.AddHours(22) },

            new() { MessageId = "d2a", FromId = "u2", Date = Day2.AddHours(9) },
            new() { MessageId = "d2b", FromId = "u1", Date = Day2.AddHours(21) },

            new() { MessageId = "d3a", FromId = "u1", Date = Day3.AddHours(10) },
            new() { MessageId = "d3b", FromId = "u1", Date = Day3.AddHours(20) }
        };

        // Act
        var statistics = new DailyOpenerStatistics(messages, TestUsers.AliceAndBob(), DayBoundary.Default);

        // Assert
        statistics.TotalDays.Should().Be(3);

        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        u1.DaysOpened.Should().Be(2);
        u1.DaysClosed.Should().Be(2);
        u1.OpenerPercentage.Should().BeApproximately(200.0 / 3, 0.001);
        u1.CloserPercentage.Should().BeApproximately(200.0 / 3, 0.001);
        u1.AverageFirstMessageTime.Should().BeCloseTo(TimeSpan.FromHours(9), TimeSpan.FromMinutes(1));
        u1.AverageLastMessageTime.Should().BeCloseTo(TimeSpan.FromTicks((TimeSpan.FromHours(21).Ticks + TimeSpan.FromHours(20).Ticks) / 2), TimeSpan.FromMinutes(1));

        var u2 = statistics.UsersResults.Single(r => r.UserId == "u2");
        u2.DaysOpened.Should().Be(1);
        u2.DaysClosed.Should().Be(1);
        u2.AverageFirstMessageTime.Should().Be(TimeSpan.FromHours(9));
        u2.AverageLastMessageTime.Should().Be(TimeSpan.FromHours(22));

        statistics.UsersResults.Sum(r => r.OpenerPercentage).Should().BeApproximately(100, 0.001);
        statistics.UsersResults.Sum(r => r.CloserPercentage).Should().BeApproximately(100, 0.001);

        statistics.FirstMessageHourDistribution[8].Should().Be(1);
        statistics.FirstMessageHourDistribution[9].Should().Be(1);
        statistics.FirstMessageHourDistribution[10].Should().Be(1);
        statistics.LastMessageHourDistribution[20].Should().Be(1);
        statistics.LastMessageHourDistribution[21].Should().Be(1);
        statistics.LastMessageHourDistribution[22].Should().Be(1);
    }

    [Fact]
    public void DailyOpenerStatistics_NoOpensForUser_AverageFirstMessageTimeIsZero()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = Day1.AddHours(7) },
            new() { MessageId = "2", FromId = "u2", Date = Day1.AddHours(23) }
        };

        // Act
        var statistics = new DailyOpenerStatistics(messages, TestUsers.AliceAndBob(), DayBoundary.Default);

        // Assert
        var u2 = statistics.UsersResults.Single(r => r.UserId == "u2");
        u2.DaysOpened.Should().Be(0);
        u2.AverageFirstMessageTime.Should().Be(TimeSpan.Zero);
        u2.AverageLastMessageTime.Should().Be(TimeSpan.FromHours(23));
    }

    [Fact]
    public void DailyOpenerStatistics_OrderedByDaysOpened_Descending()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u2", Date = Day1.AddHours(8) },
            new() { MessageId = "2", FromId = "u1", Date = Day1.AddHours(22) },

            new() { MessageId = "3", FromId = "u1", Date = Day2.AddHours(8) },
            new() { MessageId = "4", FromId = "u2", Date = Day2.AddHours(22) },

            new() { MessageId = "5", FromId = "u1", Date = Day3.AddHours(8) },
            new() { MessageId = "6", FromId = "u2", Date = Day3.AddHours(22) }
        };

        // Act
        var statistics = new DailyOpenerStatistics(messages, TestUsers.AliceAndBob(), DayBoundary.Default);

        // Assert
        statistics.UsersResults[0].UserId.Should().Be("u1");
        statistics.UsersResults[0].DaysOpened.Should().Be(2);
        statistics.UsersResults[1].UserId.Should().Be("u2");
        statistics.UsersResults[1].DaysOpened.Should().Be(1);
    }

    [Fact]
    public void AverageFirstMessageTime_PastMidnight_IsThePlainMeanSinceTheDayStarted()
    {
        // Arrange — openers at 22:00 and, a day later, 01:00: 18 h and 21 h into their 04:00 days.
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = Day1.AddHours(22) },
            new() { MessageId = "2", FromId = "u1", Date = Day3.AddHours(1) },
        };

        // Act
        var statistics = new DailyOpenerStatistics(messages, [new User { Id = "u1", FirstName = "Solo" }], new DayBoundary(4));

        // Assert
        statistics.TotalDays.Should().Be(2);
        statistics.UsersResults.Single().AverageFirstMessageTime.Should().Be(new TimeSpan(23, 30, 0));
    }

    [Fact]
    public void AverageFirstMessageTime_AtMidnight_IsThePlainMeanOfTheClockTimes()
    {
        // Arrange — the same openers, now 22 h and 1 h into their calendar days.
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = Day1.AddHours(22) },
            new() { MessageId = "2", FromId = "u1", Date = Day3.AddHours(1) },
        };

        // Act
        var statistics = new DailyOpenerStatistics(messages, [new User { Id = "u1", FirstName = "Solo" }], DayBoundary.Midnight);

        // Assert
        statistics.UsersResults.Single().AverageFirstMessageTime.Should().Be(new TimeSpan(11, 30, 0));
    }

    [Fact]
    public void ConversationPastMidnight_IsOneDay_OpenedByItsEveningAuthor()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = Day1.AddHours(23).AddMinutes(50) },
            new() { MessageId = "2", FromId = "u2", Date = Day2.AddMinutes(20) },
        };

        // Act
        var statistics = new DailyOpenerStatistics(messages, TestUsers.AliceAndBob(), DayBoundary.Default);

        // Assert
        statistics.TotalDays.Should().Be(1);
        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        var u2 = statistics.UsersResults.Single(r => r.UserId == "u2");
        (u1.DaysOpened, u1.DaysClosed).Should().Be((1, 0));
        (u2.DaysOpened, u2.DaysClosed).Should().Be((0, 1));
        u2.AverageLastMessageTime.Should().Be(TimeSpan.FromMinutes(20));

        // The hour histograms keep to the clock.
        statistics.FirstMessageHourDistribution[23].Should().Be(1);
        statistics.LastMessageHourDistribution[0].Should().Be(1);
    }

    [Fact]
    public void ConversationPastMidnight_AtMidnight_IsTwoDays()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = Day1.AddHours(23).AddMinutes(50) },
            new() { MessageId = "2", FromId = "u2", Date = Day2.AddMinutes(20) },
        };

        // Act
        var statistics = new DailyOpenerStatistics(messages, TestUsers.AliceAndBob(), DayBoundary.Midnight);

        // Assert
        statistics.TotalDays.Should().Be(2);
        statistics.UsersResults.Should().OnlyContain(result => result.DaysOpened == 1 && result.DaysClosed == 1);
    }

    [Fact]
    public void DailyOpenerStatistics_HourDistributionLengthIsAlways24()
    {
        // Arrange

        // Act
        var statistics = new DailyOpenerStatistics([], TestUsers.AliceAndBob(), DayBoundary.Default);

        // Assert
        statistics.FirstMessageHourDistribution.Should().HaveCount(24);
        statistics.LastMessageHourDistribution.Should().HaveCount(24);
    }

    [Fact]
    public void Analysis_ACommandAndTheBotsAnswerOfOneSecond_TheCommandOpensTheDay_TheAnswerClosesIt()
    {
        // Arrange — each day u1 sends a command and u2 answers it within the same second; history comes newest first.
        List<Message> newestFirst =
        [
            new() { MessageId = "4", FromId = "u2", Date = Day2.AddHours(9), Text = "Done" },
            new() { MessageId = "3", FromId = "u1", Date = Day2.AddHours(9), Text = "/start" },
            new() { MessageId = "2", FromId = "u2", Date = Day1.AddHours(9), Text = "Done" },
            new() { MessageId = "1", FromId = "u1", Date = Day1.AddHours(9), Text = "/start" },
        ];

        // Act
        var statistics = Analyses.PrivateChat("b", "Bot", newestFirst, TestUsers.AliceAndBob()).DailyOpenerStatistics;

        // Assert
        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        var u2 = statistics.UsersResults.Single(r => r.UserId == "u2");
        u1.DaysOpened.Should().Be(2);
        u1.DaysClosed.Should().Be(0);
        u2.DaysOpened.Should().Be(0);
        u2.DaysClosed.Should().Be(2);
    }

    [Fact]
    public void DailyOpenerStatistics_ServiceMessages_NeitherOpenNorCloseNorMakeADay()
    {
        // Arrange — Day 1: a service message at 07:00 before u1 at 09:00, u2 at 22:00.
        //           Day 2: u1 at 08:00, u2 at 21:00, a service message at 23:00. Day 3: service messages only.
        var messages = new List<Message>
        {
            new() { MessageId = "d1-svc", FromId = string.Empty, Date = Day1.AddHours(7) },
            new() { MessageId = "d1-u1", FromId = "u1", Date = Day1.AddHours(9) },
            new() { MessageId = "d1-u2", FromId = "u2", Date = Day1.AddHours(22) },

            new() { MessageId = "d2-u1", FromId = "u1", Date = Day2.AddHours(8) },
            new() { MessageId = "d2-u2", FromId = "u2", Date = Day2.AddHours(21) },
            new() { MessageId = "d2-svc", FromId = string.Empty, Date = Day2.AddHours(23) },

            new() { MessageId = "d3-svc", FromId = string.Empty, Date = Day3.AddHours(12) },
        };

        // Act
        var statistics = new DailyOpenerStatistics(messages, TestUsers.AliceAndBob(), DayBoundary.Default);

        // Assert
        statistics.TotalDays.Should().Be(2);

        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        var u2 = statistics.UsersResults.Single(r => r.UserId == "u2");

        u1.DaysOpened.Should().Be(2);
        u1.DaysClosed.Should().Be(0);
        u2.DaysOpened.Should().Be(0);
        u2.DaysClosed.Should().Be(2);

        statistics.FirstMessageHourDistribution[9].Should().Be(1);
        statistics.FirstMessageHourDistribution[8].Should().Be(1);
        statistics.FirstMessageHourDistribution[7].Should().Be(0);
        statistics.LastMessageHourDistribution[22].Should().Be(1);
        statistics.LastMessageHourDistribution[21].Should().Be(1);
        statistics.LastMessageHourDistribution[23].Should().Be(0);
    }
}
