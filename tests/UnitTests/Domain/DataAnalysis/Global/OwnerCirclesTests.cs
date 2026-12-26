using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public class OwnerCirclesTests
{
    private static readonly DateTime LastActiveDay = new(2024, 12, 31);
    private static readonly DateTime DayBefore = new(2023, 6, 1);
    private static readonly DateTime DayNow = new(2024, 6, 1);

    private static ChatSummary Chat(string id, int before, int now) =>
        Summaries.FromDays(id, new[] { (DayBefore, before), (DayNow, now) }.Where(day => day.Item2 > 0));

    private static IEnumerable<ChatSummary> Fillers(int count, int messages) =>
        Enumerable.Range(1, count).Select(index => Chat("f" + index.ToString("00", CultureInfo.InvariantCulture), messages, messages));

    [Fact]
    public void TheWindow_IsThe365DaysUpToTheLastActiveDay()
    {
        // Arrange — 2024 is a leap year, so its 365 days up to 31 December start on 2 January.
        var chat = Summaries.FromDays("a", [(LastActiveDay, 5), (new DateTime(2024, 1, 2), 3), (new DateTime(2024, 1, 1), 100)]);

        // Act
        var circles = new OwnerCircles([chat], LastActiveDay);

        // Assert
        circles.WindowStart.Should().Be(new DateTime(2024, 1, 2));
        circles.WindowEnd.Should().Be(LastActiveDay);
        circles.People.Should().ContainSingle().Which.Messages.Should().Be(8);
    }

    [Fact]
    public void Moves_KeepOnlyThoseWhoJoinedOrLeftTheTopFifteen()
    {
        // Arrange — fourteen steady people hold ranks 1–14; "left" holds rank 15 before and "joined" after; "edge" and
        // "edge2" move between the third layer and outside.
        var chats = Fillers(14, 1_000)
            .Append(Chat("left", 1_000, 0))
            .Append(Chat("joined", 0, 1_000))
            .Append(Chat("edge", 10, 0))
            .Append(Chat("edge2", 0, 10));

        // Act
        var circles = new OwnerCircles(chats, LastActiveDay);

        // Assert
        circles.Moves.Select(move => (move.DialogId, move.Kind)).Should().Equal(
            ("joined", CircleMoveKind.JoinedTopFifteen),
            ("left", CircleMoveKind.LeftTopFifteen));
    }

    [Fact]
    public void Moves_BetweenTheTwoInnerLayers_AreKept()
    {
        // Arrange — "x" climbs from rank 6 to rank 1 and pushes "e" from rank 5 to rank 6.
        var chats = new[] { "a", "b", "c", "d", "e" }.Select(id => Chat(id, 100, 100)).Append(Chat("x", 50, 200));

        // Act
        var circles = new OwnerCircles(chats, LastActiveDay);

        // Assert
        circles.Moves.Select(move => (move.DialogId, move.Kind)).Should().Equal(
            ("x", CircleMoveKind.MovedUp),
            ("e", CircleMoveKind.MovedDown));
    }

    [Fact]
    public void ByYear_CountsThePeopleOfEachBand()
    {
        // Arrange
        var lastActive = new DateTime(2023, 12, 31);
        var chats = new[] { ("a", 30), ("b", 150), ("c", 300), ("d", 1_200), ("e", 1_000), ("f", 10) }
            .Select(chat => Summaries.FromDays(chat.Item1, [(new DateTime(2023, 3, 1), chat.Item2)]));

        // Act
        var circles = new OwnerCircles(chats, lastActive);

        // Assert
        circles.ByYear.Should().ContainSingle().Which.PeopleInBand.Should().Equal(1, 1, 1, 2);
        circles.PeopleAtLeast.Should().Equal(5, 4, 3, 2);
    }

    [Fact]
    public void ByYear_KeepsTheYearOfMessagesWrittenOnNewYearsNightBeforeTheDayStarts()
    {
        // Arrange — at 01:00 on 1 January the day of 31 December is not over yet (days start at 04:00).
        var newYearsNight = new DateTime(2024, 1, 1, 1, 0, 0, DateTimeKind.Utc);
        List<User> users = [new() { Id = "me", FirstName = "Me" }, new() { Id = "friend", FirstName = "Friend" }];
        var messages = Enumerable.Range(0, 25)
            .Select(index => TestMessages.Text(
                index.ToString(CultureInfo.InvariantCulture), index % 2 == 0 ? "me" : "friend", newYearsNight.AddMinutes(index)))
            .ToList();
        var chat = ChatSummaryBuilder.Summarize("friend", "Friend", messages, users, new StatisticsConfiguration(), DialogKind.Private, "me");

        // Act
        var circles = new OwnerCircles([chat], new DateTime(2023, 12, 31));

        // Assert
        circles.ByYear.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Year = 2024, PeopleInBand = new[] { 1, 0, 0, 0 } });
    }
}
