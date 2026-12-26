using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Dialog;

public class PairMessagesTests
{
    private static readonly User[] Users =
    [
        new() { Id = "a", FirstName = "Halyna" },
        new() { Id = "b", FirstName = "Taras" },
        new() { Id = "c", FirstName = "Lesia" },
    ];

    private static readonly DateTime Start = new(2024, 5, 6, 10, 0, 0);

    [Fact]
    public void APairOfAGroup_CountsOnlyTheRepliesTheTwoSentEachOther_InEveryReplyFigure()
    {
        // Arrange — of the pair's five replies two answer the other: one goes to Lesia, one to oneself, one to a message
        // the history lacks.
        List<Message> messages =
        [
            At(1, "a"),
            At(2, "b"),
            At(3, "c"),
            At(4, "a", replyTo: 2),
            At(5, "b", replyTo: 1),
            At(6, "a", replyTo: 3),
            At(7, "b", replyTo: 5),
            At(8, "a", replyTo: 99),
        ];
        var group = new DialogAnalysisResult("g", "Group", messages, Users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var pair = new DialogAnalysisResult(
            "g:a|b", "Pair", PairMessages.Of(group.Messages, "a", "b"), Users[..2], new StatisticsConfiguration(), DialogKind.Private);

        // Assert
        var replies = pair.WholeDialogStatistics.ReplyStatistics!;
        replies.TotalReplies.Should().Be(2);
        replies.ResponseTimeBuckets.Sum(bucket => bucket.Count).Should().Be(2);
        replies.MaxReplyChainLength.Should().Be(2);
        pair.ParticipantsStatistics.Select(member => member.ReplyStatistics!.TotalReplies).Should().Equal(1, 1);

        var edges = group.InteractionNetwork.ReplyEdges
            .Where(edge => edge.FromUserId is "a" or "b" && edge.ToUserId is "a" or "b")
            .Sum(edge => edge.Count);
        edges.Should().Be(replies.TotalReplies, "the group's reply pairs of the two stand on the same replies");
    }

    [Fact]
    public void APairOfAGroup_LeavesTheGroupsOwnMessagesTheirReplyLinks()
    {
        // Arrange
        List<Message> messages = [At(1, "a"), At(2, "c"), At(3, "a", replyTo: 2)];

        // Act
        var pairMessages = PairMessages.Of(messages, "a", "b");

        // Assert
        pairMessages.Should().HaveCount(2);
        pairMessages[1].ReplyToMessageId.Should().BeNull();
        pairMessages[1].Text.Should().Be(messages[2].Text);
        messages[2].ReplyToMessageId.Should().Be("2");
    }

    [Fact]
    public void ATwoMemberChatWhoseRepliesAllAnswerTheOther_GivesThePairTheNumbersOfThePrivateChat()
    {
        // Arrange
        List<Message> messages =
        [
            At(1, "a"),
            At(2, "b", replyTo: 1),
            At(3, "a", replyTo: 2),
            At(4, "b"),
            At(5, "a", replyTo: 4),
        ];
        var privateChat = new DialogAnalysisResult("p", "Private", messages, Users[..2], new StatisticsConfiguration(), DialogKind.Private);

        // Act
        var pair = new DialogAnalysisResult(
            "p:a|b", "Pair", PairMessages.Of(messages, "a", "b"), Users[..2], new StatisticsConfiguration(), DialogKind.Private);

        // Assert
        var expected = privateChat.WholeDialogStatistics.ReplyStatistics!;
        var actual = pair.WholeDialogStatistics.ReplyStatistics!;
        actual.TotalReplies.Should().Be(expected.TotalReplies).And.Be(3);
        actual.AverageResponseTimeMinutes.Should().Be(expected.AverageResponseTimeMinutes);
        actual.MaxReplyChainLength.Should().Be(expected.MaxReplyChainLength);
        actual.ResponseTimeBuckets.Select(bucket => bucket.Count).Should().Equal(expected.ResponseTimeBuckets.Select(bucket => bucket.Count));
    }

    private static Message At(int minute, string fromId, int? replyTo = null) => new()
    {
        MessageId = minute.ToString(CultureInfo.InvariantCulture),
        FromId = fromId,
        Date = Start.AddMinutes(minute),
        Text = $"line {minute}",
        ReplyToMessageId = replyTo?.ToString(CultureInfo.InvariantCulture),
    };
}
