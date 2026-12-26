using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Services.Wrapped;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped.WrappedBuilderFixtures;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped;

public class WrappedBuilderGroupTests
{
    [Fact]
    public void Build_StyleInAGroup_SetsTheOwnerAgainstTheRestOfTheGroup()
    {
        // Arrange
        var history = Group([.. Texts(UserA, 10, chars: 10), .. Texts(UserB, 9, chars: 30), .. Texts(UserC, 3, chars: 10)]);

        // Act
        var result = Build(history, 2024);

        // Assert
        result.StyleComparison.Should().Be(new StyleComparisonData(OwnerMeanMessageLength: 10, RestOfTheGroupMeanMessageLength: 25));
    }

    [Theory]
    [InlineData(0, 12)]
    [InlineData(9, 12)]
    [InlineData(12, 9)]
    public void Build_StyleInAGroup_BelowTenTextsOfTheOwnerOrTheRest_IsLeftOut(int ownerTexts, int otherTexts)
    {
        // Arrange
        var history = Group([.. Texts(UserA, ownerTexts, chars: 300), .. Texts(UserB, otherTexts, chars: 10)]);

        // Act
        var result = Build(history, 2024);

        // Assert
        result.StyleComparison.Should().BeNull();
    }

    [Fact]
    public void Build_InAGroup_TheOwnersCalendarCountsOnlyTheOwnersDays()
    {
        // Arrange
        var history = Group(
            TestMessages.Text("a1", UserA.Id, new DateTime(2024, 3, 1, 10, 0, 0), "mine"),
            TestMessages.Text("a2", UserA.Id, new DateTime(2024, 3, 2, 10, 0, 0), "mine"),
            TestMessages.Text("a3", UserA.Id, new DateTime(2024, 3, 2, 11, 0, 0), "mine"),
            TestMessages.Text("b1", UserB.Id, new DateTime(2024, 3, 3, 10, 0, 0), "theirs"),
            TestMessages.Text("b2", UserB.Id, new DateTime(2024, 3, 4, 10, 0, 0), "theirs"),
            TestMessages.Text("b3", UserB.Id, new DateTime(2024, 3, 4, 11, 0, 0), "theirs"),
            TestMessages.Text("c1", UserC.Id, new DateTime(2024, 3, 4, 12, 0, 0), "theirs"));

        // Act
        var result = Build(history, 2024);

        // Assert
        var own = result.PersonalCalendar;
        own.Should().BeSameAs(result.OwnerCalendar);
        own.BiggestDay!.Day.Should().Be(new DateTime(2024, 3, 2));
        own.BiggestDay.Messages.Should().Be(2);
        own.LongestStreak!.PeriodDuration.Should().Be(2);
        own.DaysWithMessages.Should().Be(2);
        result.Calendar.DaysWithMessages.Should().Be(4);
        result.Calendar.BiggestDay!.Day.Should().Be(new DateTime(2024, 3, 4));
    }

    [Fact]
    public void Build_InAGroup_WithoutTheOwnersMessages_HasNoOwnDays()
    {
        // Arrange
        var history = Group(
            TestMessages.Text("b1", UserB.Id, new DateTime(2024, 3, 3, 10, 0, 0), "theirs"),
            TestMessages.Text("c1", UserC.Id, new DateTime(2024, 3, 4, 10, 0, 0), "theirs"));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.OwnerCalendar.Should().BeNull();
        result.PersonalCalendar.BiggestDay.Should().BeNull();
        result.PersonalCalendar.DaysWithMessages.Should().Be(0);
        result.Owner.Messages.Should().Be(0);
    }

    [Fact]
    public void Build_InAGroup_GivesTheOwnersShareAndRankAmongTheYearsAuthors()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var messages = new List<Message> { TestMessages.Text("old", UserC.Id, when.AddYears(-1), "last year") };
        messages.AddRange(Enumerable.Range(0, 5).Select(i => TestMessages.Text($"b{i}", UserB.Id, when.AddMinutes(i), "theirs")));
        messages.AddRange(Enumerable.Range(0, 3).Select(i => TestMessages.Text($"a{i}", UserA.Id, when.AddMinutes(10 + i), "mine")));
        messages.AddRange(Enumerable.Range(0, 3).Select(i => TestMessages.Text($"c{i}", UserC.Id, when.AddMinutes(20 + i), "theirs")));

        // Act
        var result = Build(Group([.. messages]), 2024);

        // Assert
        result.Owner.Share.Should().BeApproximately(3.0 / 11, 1e-9);
        var inGroup = result.InGroup!;
        inGroup.OwnerRank.Should().Be(3, "Carol wrote as many and stands above in the leaderboard");
        inGroup.OwnerIsTied.Should().BeTrue();
        inGroup.AuthorsCount.Should().Be(3);
        result.People.Should().HaveCount(3);
        result.People[0].UserId.Should().Be(UserB.Id);
    }

    [Fact]
    public void Build_InAGroup_AnOwnerTiedWithAnother_TakesTheirPlaceInTheLeaderboard()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var history = Group(
        [
            .. Enumerable.Range(0, 4).Select(i => TestMessages.Text($"c{i}", UserC.Id, when.AddMinutes(i), "theirs")),
            .. Enumerable.Range(0, 4).Select(i => TestMessages.Text($"a{i}", UserA.Id, when.AddMinutes(10 + i), "mine")),
            TestMessages.Text("b", UserB.Id, when.AddMinutes(20), "theirs"),
        ]);
        foreach (var ownerId in new[] { UserA.Id, UserC.Id })
        {
            int inTheLeaderboard = new GroupPresentationContext(history)
                .RankedMembers("test", member => member)
                .Single(member => GroupPresentationContext.ResolveMemberId(member.Statistics) == ownerId).Rank;

            // Act
            var inGroup = new WrappedBuilder().Build(history, Slice(history, 2024), ownerId, "Group", 2024).InGroup!;

            // Assert
            inGroup.OwnerRank.Should().Be(inTheLeaderboard);
            inGroup.OwnerIsTied.Should().BeTrue();
        }
    }

    [Fact]
    public void Build_InAGroup_NamesWhoRepliedToTheOwnerMost()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var history = Group(
            TestMessages.Text("a1", UserA.Id, when, "question"),
            CreateReply("c1", UserC.Id, when.AddMinutes(1), "a1"),
            CreateReply("b1", UserB.Id, when.AddMinutes(2), "a1"),
            CreateReply("b2", UserB.Id, when.AddMinutes(3), "a1"),
            CreateReply("b3", UserB.Id, when.AddMinutes(4), "a1"),
            CreateReply("a2", UserA.Id, when.AddMinutes(5), "b3"),
            CreateReply("a3", UserA.Id, when.AddMinutes(6), "c1"),
            CreateReply("a4", UserA.Id, when.AddMinutes(7), "a1"),
            CreateReply("c2", UserC.Id, when.AddMinutes(8), "b1"));

        // Act
        var result = Build(history, 2024);

        // Assert
        var inGroup = result.InGroup!;
        inGroup.TopReplier.Should().Be(new WrappedMemberCount(UserB.Id, "Bob", 3));
        inGroup.Repliers.Should().HaveCount(2);
        inGroup.RepliesReceived.Should().Be(4);
        inGroup.RepliesSent.Should().Be(2);
        inGroup.RepliedTo.Select(member => member.Name).Should().Equal("Bob", "Carol");
    }

    [Fact]
    public void Build_InAGroup_WithFewerThanThreeRepliesFromAnyone_NamesNoTopReplier()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var history = Group(
            TestMessages.Text("a1", UserA.Id, when, "question"),
            CreateReply("b1", UserB.Id, when.AddMinutes(1), "a1"),
            CreateReply("b2", UserB.Id, when.AddMinutes(2), "a1"),
            CreateReply("c1", UserC.Id, when.AddMinutes(3), "a1"));

        // Act
        var result = Build(history, 2024);

        // Assert
        var inGroup = result.InGroup!;
        inGroup.TopReplier.Should().BeNull();
        inGroup.RepliesReceived.Should().Be(3);
        inGroup.Repliers.Should().HaveCount(2);
    }

    [Fact]
    public void Build_InAGroup_TopReplierTie_GoesToWhoAnsweredTheOwnerFirst()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var messages = new List<Message> { TestMessages.Text("a1", UserA.Id, when, "question") };
        messages.AddRange(Enumerable.Range(0, 3).Select(i => CreateReply($"b{i}", UserB.Id, when.AddMinutes(10 + i), "a1")));
        messages.AddRange(Enumerable.Range(0, 3).Select(i => CreateReply($"c{i}", UserC.Id, when.AddMinutes(1 + i * 20), "a1")));

        // Act
        var result = Build(Group([.. messages]), 2024);

        // Assert
        result.InGroup!.TopReplier.Should().Be(new WrappedMemberCount(UserC.Id, "Carol", 3));
    }

    [Fact]
    public void Build_InAGroup_CountsOnlyRepliesToMessagesOfTheSameYear()
    {
        // Arrange
        var history = Group(
            TestMessages.Text("a0", UserA.Id, new DateTime(2023, 12, 20, 10, 0, 0), "last year"),
            TestMessages.Text("a1", UserA.Id, new DateTime(2024, 1, 10, 10, 0, 0), "this year"),
            CreateReply("b1", UserB.Id, new DateTime(2024, 1, 10, 11, 0, 0), "a0"),
            CreateReply("b2", UserB.Id, new DateTime(2024, 1, 10, 12, 0, 0), "a1"));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.InGroup!.RepliesReceived.Should().Be(1);
    }

    [Fact]
    public void Build_InAGroup_CountsTheYearsSessionsTheOwnerWroteIn()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var history = Group(
            TestMessages.Text("b1", UserB.Id, when, "hi"),
            TestMessages.Text("a1", UserA.Id, when.AddMinutes(5), "hi"),
            TestMessages.Text("b2", UserB.Id, when.AddHours(3), "anyone?"),
            TestMessages.Text("c1", UserC.Id, when.AddHours(3).AddMinutes(10), "me"),
            TestMessages.Text("c2", UserC.Id, when.AddHours(6), "again"),
            TestMessages.Text("a2", UserA.Id, when.AddHours(6).AddMinutes(30), "here"));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.InGroup!.SessionsWithOwner.Should().Be(2);
        result.SessionsCount.Should().Be(3);
    }

    [Fact]
    public void Build_InAGroup_NamesTheMostRepliedAndTheMostReactedMessages()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var reacted = TestMessages.Text("b1", UserB.Id, when.AddMinutes(1), "look at this");
        reacted.Reactions = [new Reaction { Emoji = "🔥", Count = 4 }];
        var history = Group(
            TestMessages.Text("a1", UserA.Id, when, "who is coming tonight?"),
            reacted,
            CreateReply("b2", UserB.Id, when.AddMinutes(2), "a1"),
            CreateReply("c1", UserC.Id, when.AddMinutes(3), "a1"),
            CreateReply("c2", UserC.Id, when.AddMinutes(4), "a1"));

        // Act
        var result = Build(history, 2024);

        // Assert
        var inGroup = result.InGroup!;
        inGroup.MostRepliedMessage!.MessageId.Should().Be("a1");
        inGroup.MostRepliedMessage.Name.Should().Be("Alice");
        inGroup.MostRepliedMessage.Preview.Should().Be("who is coming tonight?");
        inGroup.MostRepliedMessage.Count.Should().Be(3);
        inGroup.MostReactedMessage!.MessageId.Should().Be("b1");
        inGroup.MostReactedMessage.Count.Should().Be(4);
    }

    private static IEnumerable<Message> Texts(User author, int count, int chars) => Enumerable.Range(0, count)
        .Select(i => TestMessages.Text($"{author.Id}-{i}", author.Id, new DateTime(2024, 6, 1, 10, i, 0), new string('x', chars)));

    private static Message CreateReply(string id, string fromId, DateTime date, string replyToMessageId) =>
        TestMessages.Text(id, fromId, date, "reply", replyToMessageId);
}
