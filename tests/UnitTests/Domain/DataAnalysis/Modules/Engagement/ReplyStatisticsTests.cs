using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Engagement;

public class ReplyStatisticsTests
{
    private static readonly DateTime BaseDate = new(2024, 1, 1, 10, 0, 0);

    [Fact]
    public void EmptyMessages_ReturnsZeroMetrics()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new ReplyStatistics(messages);

        // Assert
        statistics.TotalMessages.Should().Be(0);
        statistics.TotalReplies.Should().Be(0);
        statistics.ReplyPercentage.Should().Be(0);
        statistics.AverageResponseTimeMinutes.Should().BeNull();
        statistics.MedianResponseTimeMinutes.Should().BeNull();
        statistics.FastestResponseTimeMinutes.Should().BeNull();
        statistics.SlowestResponseTimeMinutes.Should().BeNull();
        statistics.NonReplyMessagesCount.Should().Be(0);
        statistics.AverageReplyChainLength.Should().BeNull();
        statistics.MaxReplyChainLength.Should().BeNull();
    }

    [Fact]
    public void MessagesWithoutReplies_CountEveryMessageAsNonReply()
    {
        // Arrange
        var messages = new[]
        {
            Message("1", minutesAfterBase: 0),
            Message("2", minutesAfterBase: 5),
            Message("3", minutesAfterBase: 10)
        };

        // Act
        var statistics = new ReplyStatistics(messages);

        // Assert
        statistics.TotalMessages.Should().Be(3);
        statistics.TotalReplies.Should().Be(0);
        statistics.ReplyPercentage.Should().Be(0);
        statistics.NonReplyMessagesCount.Should().Be(3);
        statistics.AverageResponseTimeMinutes.Should().BeNull();
        statistics.MedianResponseTimeMinutes.Should().BeNull();
        statistics.FastestResponseTimeMinutes.Should().BeNull();
        statistics.SlowestResponseTimeMinutes.Should().BeNull();
    }

    [Fact]
    public void ReplyToExistingParent_CalculatesReplyPercentageAndResponseTimes()
    {
        // Arrange
        var messages = new[]
        {
            Message("1", minutesAfterBase: 0),
            Message("2", minutesAfterBase: 5, replyToMessageId: "1"),
            Message("3", minutesAfterBase: 15, replyToMessageId: "1")
        };

        // Act
        var statistics = new ReplyStatistics(messages);

        // Assert
        statistics.TotalMessages.Should().Be(3);
        statistics.TotalReplies.Should().Be(2);
        statistics.ReplyPercentage.Should().BeApproximately(66.6667, 0.0001);
        statistics.NonReplyMessagesCount.Should().Be(1);
        statistics.AverageResponseTimeMinutes.Should().Be(10);
        statistics.MedianResponseTimeMinutes.Should().Be(10); // median of {5, 15}
        statistics.FastestResponseTimeMinutes.Should().Be(5);
        statistics.SlowestResponseTimeMinutes.Should().Be(15);
    }

    [Fact]
    public void NonRepliesAndReplies_AddUpToTheTotal_WithAMessageOfNoTextOrMedia()
    {
        // Arrange
        var empty = Message("2", minutesAfterBase: 5);
        empty.Text = string.Empty;
        var messages = new[]
        {
            Message("1", minutesAfterBase: 0),
            empty,
            Message("3", minutesAfterBase: 10, replyToMessageId: "1"),
        };

        // Act
        var statistics = new ReplyStatistics(messages);

        // Assert
        statistics.TotalMessages.Should().Be(3);
        statistics.TotalReplies.Should().Be(1);
        statistics.NonReplyMessagesCount.Should().Be(2);
    }

    [Fact]
    public void ReplyToMissingParent_CountsReplyButExcludesResponseTime()
    {
        // Arrange
        var messages = new[]
        {
            Message("1", minutesAfterBase: 0),
            Message("2", minutesAfterBase: 5, replyToMessageId: "missing")
        };

        // Act
        var statistics = new ReplyStatistics(messages);

        // Assert
        statistics.TotalReplies.Should().Be(1);
        statistics.ReplyPercentage.Should().Be(50);
        statistics.NonReplyMessagesCount.Should().Be(1);
        statistics.AverageResponseTimeMinutes.Should().BeNull();
        statistics.MedianResponseTimeMinutes.Should().BeNull();
        statistics.FastestResponseTimeMinutes.Should().BeNull();
        statistics.SlowestResponseTimeMinutes.Should().BeNull();
    }

    [Fact]
    public void ReplyEarlierThanParent_CountsReplyButExcludesResponseTime()
    {
        // Arrange
        var messages = new[]
        {
            Message("1", minutesAfterBase: 10),
            Message("2", minutesAfterBase: 5, replyToMessageId: "1")
        };

        // Act
        var statistics = new ReplyStatistics(messages);

        // Assert
        statistics.TotalReplies.Should().Be(1);
        statistics.AverageResponseTimeMinutes.Should().BeNull();
        statistics.MedianResponseTimeMinutes.Should().BeNull();
        statistics.FastestResponseTimeMinutes.Should().BeNull();
        statistics.SlowestResponseTimeMinutes.Should().BeNull();
    }

    [Fact]
    public void LinearReplyChain_CalculatesMaxAndAverageChainLength()
    {
        // Arrange
        var messages = new[]
        {
            Message("1", minutesAfterBase: 0),
            Message("2", minutesAfterBase: 1, replyToMessageId: "1"),
            Message("3", minutesAfterBase: 2, replyToMessageId: "2")
        };

        // Act
        var statistics = new ReplyStatistics(messages);

        // Assert
        statistics.MaxReplyChainLength.Should().Be(3);
        statistics.AverageReplyChainLength.Should().Be(3);
    }

    [Fact]
    public void BranchingReplyChain_DoesNotDuplicateProcessedMessages()
    {
        // Arrange
        var messages = new[]
        {
            Message("1", minutesAfterBase: 0),
            Message("2", minutesAfterBase: 1, replyToMessageId: "1"),
            Message("3", minutesAfterBase: 2, replyToMessageId: "1"),
            Message("4", minutesAfterBase: 3, replyToMessageId: "3")
        };

        // Act
        var statistics = new ReplyStatistics(messages);

        // Assert
        statistics.MaxReplyChainLength.Should().Be(4);
        statistics.AverageReplyChainLength.Should().Be(4);
    }

    [Fact]
    public void DuplicateMessageIds_DoNotThrowAndUseFirstParentForResponseTime()
    {
        // Arrange
        var messages = new[]
        {
            Message("1", minutesAfterBase: 0),
            Message("1", minutesAfterBase: 100),
            Message("2", minutesAfterBase: 10, replyToMessageId: "1")
        };

        // Act
        Action act = () => _ = new ReplyStatistics(messages);
        var statistics = new ReplyStatistics(messages);

        // Assert
        act.Should().NotThrow();
        statistics.TotalReplies.Should().Be(1);
        statistics.AverageResponseTimeMinutes.Should().Be(10);
        statistics.MedianResponseTimeMinutes.Should().Be(10);
        statistics.MaxReplyChainLength.Should().Be(2);
    }

    [Fact]
    public void LeafFirstOrdering_StillResolvesChainFromRoot()
    {
        // Arrange — input order is leaf → middle → root, forcing the swim-up-to-root loop.
        var leaf = Message("3", minutesAfterBase: 20, replyToMessageId: "2");
        var middle = Message("2", minutesAfterBase: 10, replyToMessageId: "1");
        var root = Message("1", minutesAfterBase: 0);

        // Act
        var statistics = new ReplyStatistics(new[] { leaf, middle, root });

        // Assert
        statistics.TotalMessages.Should().Be(3);
        statistics.TotalReplies.Should().Be(2);
        statistics.MaxReplyChainLength.Should().Be(3);
        statistics.AverageReplyChainLength.Should().Be(3);
        statistics.AverageResponseTimeMinutes.Should().Be(10);
    }

    [Fact]
    public async Task ReplyChain_HandlesCycleWithoutHanging()
    {
        // Arrange — two messages forming a reply cycle: M1 ↔ M2.
        var m1 = Message("M1", minutesAfterBase: 0, replyToMessageId: "M2");
        var m2 = Message("M2", minutesAfterBase: 5, replyToMessageId: "M1");
        var messages = new[] { m1, m2 };

        // Act — under a watchdog, so a cycle followed forever fails fast instead of hanging the suite.
        var cancellationToken = TestContext.Current.CancellationToken;
        var statsTask = Task.Run(() => new ReplyStatistics(messages), cancellationToken);
        var completed = await Task.WhenAny(statsTask, Task.Delay(TimeSpan.FromSeconds(2), cancellationToken));
        cancellationToken.ThrowIfCancellationRequested();

        // Assert
        completed.Should().BeSameAs(statsTask);
        var statistics = await statsTask;
        statistics.MaxReplyChainLength.Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task ReplyChain_HandlesLongerCycleWithoutHanging()
    {
        // Arrange — three-way cycle A → B → C → A.
        var a = Message("A", minutesAfterBase: 0, replyToMessageId: "C");
        var b = Message("B", minutesAfterBase: 1, replyToMessageId: "A");
        var c = Message("C", minutesAfterBase: 2, replyToMessageId: "B");

        // Act
        var cancellationToken = TestContext.Current.CancellationToken;
        var statsTask = Task.Run(() => new ReplyStatistics(new[] { a, b, c }), cancellationToken);
        var completed = await Task.WhenAny(statsTask, Task.Delay(TimeSpan.FromSeconds(2), cancellationToken));
        cancellationToken.ThrowIfCancellationRequested();

        // Assert
        completed.Should().BeSameAs(statsTask);
        var statistics = await statsTask;
        statistics.MaxReplyChainLength.Should().BeGreaterThanOrEqualTo(3);
    }

    [Fact]
    public void ReplyChain_HandlesMessagesWithNullMessageId()
    {
        // Arrange — a service-style message with a null MessageId mixed with normal replies.
        var serviceMessage = new Message
        {
            MessageId = null!,
            Date = BaseDate,
            Text = "service",
            ReplyToMessageId = string.Empty
        };
        var root = Message("R", minutesAfterBase: 1);
        var reply = Message("R1", minutesAfterBase: 5, replyToMessageId: "R");
        var orphanReply = Message("R2", minutesAfterBase: 10, replyToMessageId: "missing");
        var messages = new[] { serviceMessage, root, reply, orphanReply };

        // Act
        Action act = () => _ = new ReplyStatistics(messages);

        // Assert
        act.Should().NotThrow();
        var statistics = new ReplyStatistics(messages);
        statistics.TotalMessages.Should().Be(4);
        statistics.TotalReplies.Should().Be(2);
        statistics.AverageResponseTimeMinutes.Should().Be(4);
        statistics.MaxReplyChainLength.Should().Be(2);
    }

    [Fact]
    public void DuplicateMessageId_DeterministicallyKeepsEarliest()
    {
        // Arrange — two messages share id "1"; the one at minute 0 is the deterministic winner.
        var messages = new[]
        {
            Message("1", minutesAfterBase: 0),
            Message("1", minutesAfterBase: 60),
            Message("reply", minutesAfterBase: 30, replyToMessageId: "1"),
        };

        // Act
        var statistics = new ReplyStatistics(messages);

        // Assert — response time must be against the earliest "1" (30 min), not the later one.
        statistics.TotalReplies.Should().Be(1);
        statistics.AverageResponseTimeMinutes.Should().Be(30);
    }

    [Fact]
    public void ParticipantSlice_TimesItsRepliesAgainstOriginalsWrittenByAnyone()
    {
        // Arrange — "u1" answers "u2" after 5 and 60 minutes, "u2" answers "u1" after 2 minutes and itself after 10.
        var messages = new[]
        {
            Message("1", minutesAfterBase: 0, fromId: "u2"),
            Message("2", minutesAfterBase: 5, replyToMessageId: "1", fromId: "u1"),
            Message("3", minutesAfterBase: 7, replyToMessageId: "2", fromId: "u2"),
            Message("4", minutesAfterBase: 17, replyToMessageId: "3", fromId: "u2"),
            Message("5", minutesAfterBase: 77, replyToMessageId: "4", fromId: "u1"),
        };
        var users = new[] { new User { Id = "u1", FirstName = "First" }, new User { Id = "u2", FirstName = "Second" } };

        // Act
        var analysis = Analyses.PrivateChat("dialog", "Dialog", messages, users);
        var all = analysis.UsersStatistics.Single(stats => stats.User is null).Replies;
        var first = analysis.UsersStatistics.Single(stats => stats.User?.Id == "u1").Replies;
        var second = analysis.UsersStatistics.Single(stats => stats.User?.Id == "u2").Replies;

        // Assert
        first.TotalReplies.Should().Be(2);
        first.FastestResponseTimeMinutes.Should().Be(5);
        first.SlowestResponseTimeMinutes.Should().Be(60);
        first.AverageResponseTimeMinutes.Should().Be(32.5);

        second.TotalReplies.Should().Be(2);
        second.FastestResponseTimeMinutes.Should().Be(2);
        second.SlowestResponseTimeMinutes.Should().Be(10);
        second.MedianResponseTimeMinutes.Should().Be(6);

        all.FastestResponseTimeMinutes.Should().Be(2);
        all.SlowestResponseTimeMinutes.Should().Be(60);
        (PairsCount(first) + PairsCount(second)).Should().Be(PairsCount(all)).And.Be(4);
    }

    [Fact]
    public void ParticipantSlice_LeavesChainLengthsToTheWholeDialog()
    {
        // Arrange — one chain of three messages crossing both participants.
        var messages = new[]
        {
            Message("1", minutesAfterBase: 0, fromId: "u1"),
            Message("2", minutesAfterBase: 5, replyToMessageId: "1", fromId: "u2"),
            Message("3", minutesAfterBase: 9, replyToMessageId: "2", fromId: "u1"),
        };
        var users = new[] { new User { Id = "u1", FirstName = "First" }, new User { Id = "u2", FirstName = "Second" } };

        // Act
        var analysis = Analyses.PrivateChat("dialog", "Dialog", messages, users);

        // Assert
        var all = analysis.UsersStatistics.Single(stats => stats.User is null).Replies;
        all.MaxReplyChainLength.Should().Be(3);
        all.AverageReplyChainLength.Should().Be(3);

        foreach (var participant in analysis.UsersStatistics.Where(stats => stats.User is not null))
        {
            participant.Replies.MaxReplyChainLength.Should().BeNull();
            participant.Replies.AverageReplyChainLength.Should().BeNull();
        }
    }

    [Fact]
    public void ReplyStatistics_DuplicateMessageIds_DoesNotThrow()
    {
        // Arrange
        var date = new DateTime(2024, 1, 1, 10, 0, 0);
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "a", Date = date, Text = "hi" },
            new Message { MessageId = "1", FromId = "b", Date = date.AddMinutes(1), Text = "duplicate id" },
            new Message { MessageId = "2", FromId = "a", Date = date.AddMinutes(2), Text = "reply", ReplyToMessageId = "1" },
        };

        // Act
        Action act = () => _ = new ReplyStatistics(messages);

        // Assert
        act.Should().NotThrow();
    }

    private static int PairsCount(ReplyStatistics statistics) => statistics.ResponseTimeBuckets.Sum(bucket => bucket.Count);

    private static Message Message(string messageId, int minutesAfterBase, string replyToMessageId = "", string fromId = "")
    {
        return new Message
        {
            MessageId = messageId,
            FromId = fromId,
            Date = BaseDate.AddMinutes(minutesAfterBase),
            Text = "message",
            ReplyToMessageId = replyToMessageId
        };
    }
}
