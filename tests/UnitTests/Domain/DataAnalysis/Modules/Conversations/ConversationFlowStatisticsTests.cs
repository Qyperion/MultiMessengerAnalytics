using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public class ConversationFlowStatisticsTests
{
    private static readonly DateTime BaseDate = new(2024, 1, 15, 10, 0, 0);

    private static DialogSession Session(int index, string starterUserId, string closerUserId, int messageCount = 3)
    {
        var messages = new List<Message>();
        var date = BaseDate.AddHours(index * 24);
        messages.Add(new Message { MessageId = $"{index}-0", FromId = starterUserId, Date = date });
        for (int i = 1; i < messageCount - 1; i++)
            messages.Add(new Message { MessageId = $"{index}-{i}", FromId = starterUserId, Date = date.AddMinutes(i) });
        if (messageCount > 1)
            messages.Add(new Message { MessageId = $"{index}-last", FromId = closerUserId, Date = date.AddMinutes(messageCount) });

        return new DialogSession
        {
            Index = index,
            Start = messages[0].Date,
            End = messages[^1].Date,
            Messages = messages,
            GapBefore = index == 0 ? null : TimeSpan.FromHours(2)
        };
    }

    [Fact]
    public void ConversationFlow_NoSessions_ShouldHaveEmptyResults()
    {
        // Arrange
        var sessions = Array.Empty<DialogSession>();

        // Act
        var flow = new ConversationFlowStatistics(sessions, TestUsers.AliceAndBob());

        // Assert
        flow.AnalyzedTransitionsCount.Should().Be(0);
        flow.UsersResults.Should().BeEmpty();
        flow.FirstStarterUserId.Should().BeNull();
        flow.LastCloserUserId.Should().BeNull();
    }

    [Fact]
    public void ConversationFlow_SingleSession_ShouldHaveNoTransitionsButReportFirstAndLast()
    {
        // Arrange
        var sessions = new List<DialogSession> { Session(0, "u1", "u2") };

        // Act
        var flow = new ConversationFlowStatistics(sessions, TestUsers.AliceAndBob());

        // Assert
        flow.AnalyzedTransitionsCount.Should().Be(0);
        flow.UsersResults.Should().BeEmpty();
        flow.FirstStarterUserId.Should().Be("u1");
        flow.LastCloserUserId.Should().Be("u2");
    }

    [Fact]
    public void ConversationFlow_ThreeSessions_ShouldComputeKillersAndRevivers()
    {
        // Arrange — closers: u2, u1, u1; starters of next sessions: u1, u2 → 2 transitions.
        var sessions = new List<DialogSession>
        {
            Session(0, "u1", "u2"),
            Session(1, "u1", "u1"),
            Session(2, "u2", "u1")
        };

        // Act
        var flow = new ConversationFlowStatistics(sessions, TestUsers.AliceAndBob());

        // Assert
        flow.AnalyzedTransitionsCount.Should().Be(2);
        flow.FirstStarterUserId.Should().Be("u1");
        flow.LastCloserUserId.Should().Be("u1");

        var u1 = flow.UsersResults.Single(r => r.UserId == "u1");
        u1.KillerCount.Should().Be(1);
        u1.ReviverCount.Should().Be(1);
        u1.NetReviverScore.Should().Be(0);

        var u2 = flow.UsersResults.Single(r => r.UserId == "u2");
        u2.KillerCount.Should().Be(1);
        u2.ReviverCount.Should().Be(1);
        u2.NetReviverScore.Should().Be(0);
    }

    [Fact]
    public void ConversationFlow_SkewedRevivers_ShouldOrderByNetScoreDescending()
    {
        // Arrange — closers are always u2, openers of follow-up sessions always u1.
        var sessions = new List<DialogSession>
        {
            Session(0, "u1", "u2"),
            Session(1, "u1", "u2"),
            Session(2, "u1", "u2"),
            Session(3, "u1", "u2")
        };

        // Act
        var flow = new ConversationFlowStatistics(sessions, TestUsers.AliceAndBob());

        // Assert
        flow.AnalyzedTransitionsCount.Should().Be(3);
        flow.UsersResults[0].UserId.Should().Be("u1");
        flow.UsersResults[0].NetReviverScore.Should().Be(3);
        flow.UsersResults[1].UserId.Should().Be("u2");
        flow.UsersResults[1].NetReviverScore.Should().Be(-3);
    }

    [Fact]
    public void ConversationFlow_AllSelfClosedAndOpened_ShouldStillBalance()
    {
        // Arrange
        var sessions = new List<DialogSession>
        {
            Session(0, "u1", "u1"),
            Session(1, "u1", "u1")
        };

        // Act
        var flow = new ConversationFlowStatistics(sessions, TestUsers.AliceAndBob());

        // Assert
        flow.AnalyzedTransitionsCount.Should().Be(1);
        var u1 = flow.UsersResults.Single(r => r.UserId == "u1");
        u1.KillerCount.Should().Be(1);
        u1.ReviverCount.Should().Be(1);
        u1.NetReviverScore.Should().Be(0);

        var u2 = flow.UsersResults.Single(r => r.UserId == "u2");
        u2.KillerCount.Should().Be(0);
        u2.ReviverCount.Should().Be(0);
    }

    [Fact]
    public void ConversationFlow_EveryTransitionHasOneKillerAndOneReviver()
    {
        // Arrange
        var sessions = new List<DialogSession>
        {
            Session(0, "u1", "u2"),
            Session(1, "u1", "u1"),
            Session(2, "u2", "u2"),
            Session(3, "u1", "u1")
        };

        // Act
        var flow = new ConversationFlowStatistics(sessions, TestUsers.AliceAndBob());

        // Assert
        flow.UsersResults.Sum(r => r.KillerCount).Should().Be(flow.AnalyzedTransitionsCount);
        flow.UsersResults.Sum(r => r.ReviverCount).Should().Be(flow.AnalyzedTransitionsCount);
    }

    [Fact]
    public void ConversationFlow_OverSessionsWithLinesWithNoAuthorAround_CountsEveryTransition()
    {
        // Arrange — the group's creation opens the history, a pin falls in the pause and a join closes it.
        var messages = new List<Message>
        {
            Joined("created", BaseDate),
            Authored("1", "u1", BaseDate.AddHours(1)),
            Authored("2", "u2", BaseDate.AddHours(1).AddMinutes(5)),
            new() { MessageId = "pin", Date = BaseDate.AddHours(3) },
            Authored("3", "u2", BaseDate.AddHours(5)),
            Authored("4", "u1", BaseDate.AddHours(5).AddMinutes(5)),
            Joined("joined", BaseDate.AddHours(8)),
        };
        var sessions = new DialogSessionStatistics(messages, new StatisticsConfiguration()).Sessions;

        // Act
        var flow = new ConversationFlowStatistics(sessions, TestUsers.AliceAndBob());

        // Assert
        sessions.Should().HaveCount(2);
        flow.FirstStarterUserId.Should().Be("u1");
        flow.LastCloserUserId.Should().Be("u1");
        flow.AnalyzedTransitionsCount.Should().Be(1);
        flow.ResultByUserId["u2"].KillerCount.Should().Be(1);
        flow.ResultByUserId["u2"].ReviverCount.Should().Be(1);
    }

    private static Message Authored(string id, string fromId, DateTime date) => new() { MessageId = id, FromId = fromId, Date = date };

    private static Message Joined(string id, DateTime date) => new()
    {
        MessageId = id,
        Date = date,
        ServiceAction = new MessageServiceAction { Type = MembershipEventType.Joined },
    };
}
