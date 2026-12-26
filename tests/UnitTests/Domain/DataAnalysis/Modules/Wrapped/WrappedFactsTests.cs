using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Wrapped;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Wrapped;

public sealed class WrappedFactsTests
{
    [Fact]
    public void LateNights_KeepTheBusiestNightsUpToTheCap_InTheOrderOfTheirDays()
    {
        // Arrange — night n holds n + 1 messages, so the latest nights are the busiest.
        var messages = new List<Message>();
        int nights = StatisticsConstants.Wrapped.MaxNightRows + 2;
        for (int night = 0; night < nights; night++)
        {
            for (int message = 0; message <= night; message++)
                messages.Add(TestMessages.Text($"n{night}-{message}", "u1", new DateTime(2024, 3, 2 + night, 1, message, 0)));
        }

        // Act
        var lateNights = Facts(messages).LateNights!;

        // Assert
        lateNights.BusiestNights.Select(night => night.Messages.Count).Should().Equal(
            Enumerable.Range(3, StatisticsConstants.Wrapped.MaxNightRows));
        lateNights.BusiestNights.Select(night => night.Day).Should().BeInAscendingOrder();
    }

    [Fact]
    public void LateNights_Latest_IsTheLatestByTheClock_AndOfEqualTimesTheEarlierNight()
    {
        // Arrange
        var messages = new List<Message>
        {
            TestMessages.Text("early", "u1", new DateTime(2024, 3, 2, 1, 0, 0)),
            TestMessages.Text("first", "u2", new DateTime(2024, 3, 5, 3, 15, 0)),
            TestMessages.Text("second", "u1", new DateTime(2024, 4, 9, 3, 15, 0)),
        };

        // Act
        var facts = Facts(messages);

        // Assert
        facts.LateNights!.Latest.MessageId.Should().Be("first");
        facts.NightMessagesOf("u1").Should().Be(2);
        facts.NightMessagesOf("u2").Should().Be(1);
    }

    [Theory]
    [InlineData(0, null, 0)]
    [InlineData(4, "03:30", 2)]
    [InlineData(6, "05:45", 3)]
    [InlineData(9, "05:45", 3)]
    [InlineData(22, "05:45", 3)]
    public void LateNights_EndAtTheDayStart_ButNoLaterThanTheMorning(int dayStartHour, string? latest, int nightMessages)
    {
        // Arrange
        var messages = new[] { "00:10", "03:30", "05:45", "07:45", "12:00", "21:00" }
            .Select((time, index) => TestMessages.Text($"m{index}", "u1", new DateTime(2024, 3, 2).Add(TimeSpan.Parse(time, CultureInfo.InvariantCulture))))
            .ToList();
        var configuration = new StatisticsConfiguration { DayBoundary = new DayBoundary(dayStartHour) };

        // Act
        var facts = new WrappedFacts(new DialogAnalysisResult("p", "Private", messages, TestUsers.AliceAndBob(), configuration, DialogKind.Private));

        // Assert
        facts.LateNights?.Latest.Date.ToString("HH:mm", CultureInfo.InvariantCulture).Should().Be(latest);
        facts.NightMessagesOf("u1").Should().Be(nightMessages);
        facts.NightEnd.Should().Be(TimeSpan.FromHours(Math.Min(dayStartHour, 6)));
    }

    [Fact]
    public void PhotoDay_OfTwoEqualDays_IsTheEarlier()
    {
        // Arrange
        var messages = new List<Message>
        {
            Photo("p1", "u1", new DateTime(2024, 4, 10, 12, 0, 0)),
            Photo("p2", "u2", new DateTime(2024, 4, 10, 13, 0, 0)),
            Photo("p3", "u2", new DateTime(2024, 4, 10, 14, 0, 0)),
            Photo("p4", "u1", new DateTime(2024, 4, 12, 12, 0, 0)),
            Photo("p5", "u1", new DateTime(2024, 4, 12, 13, 0, 0)),
            Photo("p6", "u1", new DateTime(2024, 4, 12, 14, 0, 0)),
        };

        // Act
        var photoDay = Facts(messages).PhotoDay!;

        // Assert
        photoDay.Day.Should().Be(new DateTime(2024, 4, 10));
        photoDay.Photos.Select(photo => photo.MessageId).Should().Equal("p1", "p2", "p3");
    }

    [Fact]
    public void ReactionsByOthersOn_LeaveOutTheAuthorsOwnTap()
    {
        // Arrange
        var message = TestMessages.Text("m1", "u1", new DateTime(2024, 6, 1, 10, 0, 0));
        message.Reactions =
        [
            new Reaction { Emoji = "👍", Count = 2, ReactorUserIds = ["u1", "u2"] },
            new Reaction { Emoji = "🔥", Count = 1, ReactorUserIds = ["u1"] },
            new Reaction { Emoji = "😂", Count = 3 },
        ];

        // Act
        var reactions = Facts([message, TestMessages.Text("m2", "u2", new DateTime(2024, 6, 1, 11, 0, 0))]).ReactionsByOthersOn("u1");

        // Assert
        reactions.Select(reaction => (reaction.Emoji, reaction.Count)).Should().Equal(("👍", 1), ("😂", 3));
        message.Reactions[0].Count.Should().Be(2);
    }

    [Fact]
    public void Days_CountEachStatisticsDay_FromItsEarliestMessage_WithoutServiceMessages_AndAnAuthorsDaysOnlyTheirs()
    {
        // Arrange
        var messages = new List<Message>
        {
            TestMessages.Text("evening", "u1", new DateTime(2024, 3, 1, 10, 0, 0)),
            TestMessages.Service("pinned", new DateTime(2024, 3, 1, 9, 0, 0)),
            TestMessages.Text("night", "u2", new DateTime(2024, 3, 2, 2, 0, 0)),
            TestMessages.Text("noon", "u2", new DateTime(2024, 3, 2, 12, 0, 0)),
            TestMessages.Service("renamed", new DateTime(2024, 3, 5, 12, 0, 0)),
        };

        // Act
        var facts = Facts(messages);

        // Assert
        facts.Days.Should().Equal(
            new CalendarDay(new DateTime(2024, 3, 1), 2, "evening"),
            new CalendarDay(new DateTime(2024, 3, 2), 1, "noon"));
        facts.DaysOf("u2").Should().Equal(
            new CalendarDay(new DateTime(2024, 3, 1), 1, "night"),
            new CalendarDay(new DateTime(2024, 3, 2), 1, "noon"));
    }

    [Fact]
    public void MonthlyMessages_GoByTheClock_SoNewYearsNightPastMidnightCountsInNoMonthOfTheOldYear()
    {
        // Arrange
        var messages = new List<Message>
        {
            TestMessages.Text("march", "u1", new DateTime(2024, 3, 10, 12, 0, 0)),
            TestMessages.Text("march-reply", "u2", new DateTime(2024, 3, 10, 12, 5, 0)),
            TestMessages.Text("eve", "u1", new DateTime(2024, 12, 31, 23, 0, 0)),
            TestMessages.Text("past-midnight", "u1", new DateTime(2025, 1, 1, 1, 0, 0)),
            TestMessages.Service("pinned", new DateTime(2024, 3, 11, 12, 0, 0)),
        };

        // Act
        var facts = Facts(messages);

        // Assert
        facts.MonthlyMessages(2024).Should().Equal(0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 1);
        facts.MonthlyMessagesOf("u1", 2024).Should().Equal(0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 1);
    }

    [Fact]
    public void SessionsWith_CountTheSessionsTheAuthorWroteIn()
    {
        // Arrange
        var messages = new List<Message>
        {
            TestMessages.Text("morning", "u1", new DateTime(2024, 5, 1, 10, 0, 0)),
            TestMessages.Text("morning-reply", "u2", new DateTime(2024, 5, 1, 10, 5, 0)),
            TestMessages.Text("evening", "u2", new DateTime(2024, 5, 1, 18, 0, 0)),
        };

        // Act
        var facts = Facts(messages);

        // Assert
        facts.SessionsWith("u1").Should().Be(1);
        facts.SessionsWith("u2").Should().Be(2);
    }

    private static WrappedFacts Facts(IReadOnlyCollection<Message> messages) =>
        new(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

    private static Message Photo(string id, string fromId, DateTime date)
    {
        var photo = TestMessages.Text(id, fromId, date, string.Empty);
        photo.Media = new() { Type = MediaType.Photo };
        return photo;
    }
}
