using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public class DialogQuestionStatisticsTests
{
    private static readonly TimeSpan AnswerWindow = TimeSpan.FromMinutes(45);
    private static readonly DateTime BaseDate = new(2024, 1, 1, 10, 0, 0);

    [Fact]
    public void EmptyMessages_ReturnsZeroMetrics()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new DialogQuestionStatistics(messages, TestUsers.AliceAndBob(), AnswerWindow);

        // Assert
        statistics.TotalQuestions.Should().Be(0);
        statistics.AnsweredPercentage.Should().Be(0);
        statistics.UsersResults.Should().BeEmpty();
        statistics.MonthlyQuestions.Should().BeEmpty();
    }

    [Fact]
    public void CrossAuthorReplyWithinWindow_CountsAsAnswered()
    {
        // Arrange — u1 asks, u2 replies 5 min later (answered); u2 asks, u1 replies 2 h later (not answered).
        var messages = new[]
        {
            Message("u1", "are you there?", minutes: 0),
            Message("u2", "yes!", minutes: 5),
            Message("u2", "still around?", minutes: 10),
            Message("u1", "back now", minutes: 130),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, TestUsers.AliceAndBob(), AnswerWindow);

        // Assert
        statistics.TotalQuestions.Should().Be(2);
        statistics.AnsweredPercentage.Should().Be(50);

        statistics.UsersResults.Single(r => r.UserId == "u1").QuestionsAsked.Should().Be(1);
        statistics.UsersResults.Single(r => r.UserId == "u2").QuestionsAsked.Should().Be(1);
        statistics.UsersResults.Single(r => r.UserId == "u2").AnswersGiven.Should().Be(1);
        statistics.UsersResults.Single(r => r.UserId == "u1").AnswersGiven.Should().Be(0);
    }

    [Fact]
    public void SameAuthorFollowUp_DoesNotCountAsAnswer()
    {
        // Arrange — u1 asks then immediately answers their own message: not a cross-author answer.
        var messages = new[]
        {
            Message("u1", "what time?", minutes: 0),
            Message("u1", "nevermind", minutes: 1),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, TestUsers.AliceAndBob(), AnswerWindow);

        // Assert
        statistics.TotalQuestions.Should().Be(1);
        statistics.AnsweredPercentage.Should().Be(0);
    }

    [Fact]
    public void LineWithNoAuthorRightAfterAQuestion_LeavesTheAnswerToTheNextMessageWithAnAuthor()
    {
        // Arrange — a join lands between the question and the other person's reply.
        var messages = new[]
        {
            Message("u1", "are you there?", minutes: 0),
            MemberEvent(minutes: 1),
            Message("u2", "yes!", minutes: 3),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, TestUsers.AliceAndBob(), AnswerWindow);

        // Assert
        statistics.TotalQuestions.Should().Be(1);
        statistics.AnsweredPercentage.Should().Be(100);
        statistics.UsersResults.Single(r => r.UserId == "u2").AnswersGiven.Should().Be(1);
        statistics.UsersResults.Single(r => r.UserId == "u1").AnswersGiven.Should().Be(0);
    }

    [Fact]
    public void LineWithNoAuthor_IsNeverAQuestion()
    {
        // Arrange — a pinned line keeps the text of a question but has no author.
        var messages = new[]
        {
            new Message { MessageId = "p1", Date = BaseDate, Text = "who is coming?" },
            Message("u1", "me", minutes: 2),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, TestUsers.AliceAndBob(), AnswerWindow);

        // Assert
        statistics.TotalQuestions.Should().Be(0);
        statistics.MonthlyQuestions.Should().BeEmpty();
        statistics.UsersResults.Should().OnlyContain(r => r.AnswersGiven == 0);
    }

    [Fact]
    public void AnswerAfterALineWithNoAuthor_IsTimedFromTheQuestion()
    {
        // Arrange — the event sits inside the window, the reply lands past it.
        var messages = new[]
        {
            Message("u1", "are you there?", minutes: 0),
            MemberEvent(minutes: 30),
            Message("u2", "yes!", minutes: 50),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, TestUsers.AliceAndBob(), AnswerWindow);

        // Assert
        statistics.TotalQuestions.Should().Be(1);
        statistics.AnsweredPercentage.Should().Be(0, "the reply lands past the 45-minute answer window");
        statistics.UsersResults.Single(r => r.UserId == "u2").AnswersGiven.Should().Be(0);
    }

    [Fact]
    public void MonthlyQuestions_AreBucketedAndOrdered()
    {
        // Arrange
        var messages = new[]
        {
            Message("u1", "jan q1?", new DateTime(2024, 1, 5, 10, 0, 0)),
            Message("u2", "jan q2?", new DateTime(2024, 1, 20, 10, 0, 0)),
            Message("u1", "feb q1?", new DateTime(2024, 2, 1, 10, 0, 0)),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, TestUsers.AliceAndBob(), AnswerWindow);

        // Assert
        statistics.MonthlyQuestions.Should().HaveCount(2);
        statistics.MonthlyQuestions[0].Year.Should().Be(2024);
        statistics.MonthlyQuestions[0].Month.Should().Be(1);
        statistics.MonthlyQuestions[0].Count.Should().Be(2);
        statistics.MonthlyQuestions[1].Month.Should().Be(2);
        statistics.MonthlyQuestions[1].Count.Should().Be(1);
    }

    [Fact]
    public void ReplyToQuestionFromAnotherAuthor_CountsAsReplyAnswered()
    {
        // Arrange
        var messages = new[]
        {
            Message("u1", "are you there?", minutes: 0, messageId: "q1"),
            Message("u2", "yep", minutes: 5, messageId: "a1", replyTo: "q1"),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, TestUsers.AliceAndBob(), AnswerWindow);

        // Assert
        statistics.TotalQuestions.Should().Be(1);
        statistics.ReplyAnsweredPercentage.Should().Be(100);
        statistics.UsersResults.Single(r => r.UserId == "u2").ReplyAnswersGiven.Should().Be(1);
        statistics.UsersResults.Single(r => r.UserId == "u1").ReplyAnswersGiven.Should().Be(0);
    }

    [Fact]
    public void NextCrossAuthorMessageWithoutReplyLink_IsWindowAnswered_ButNotReplyAnswered()
    {
        // Arrange
        var messages = new[]
        {
            Message("u1", "are you there?", minutes: 0, messageId: "q1"),
            Message("u2", "unrelated thought", minutes: 5, messageId: "m2"),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, TestUsers.AliceAndBob(), AnswerWindow);

        // Assert
        statistics.AnsweredPercentage.Should().Be(100);
        statistics.ReplyAnsweredPercentage.Should().Be(0);
        statistics.UsersResults.Single(r => r.UserId == "u2").ReplyAnswersGiven.Should().Be(0);
    }

    [Fact]
    public void LateReplyBeyondAnswerWindow_IsReplyAnswered_ButNotWindowAnswered()
    {
        // Arrange
        var messages = new[]
        {
            Message("u1", "still around?", minutes: 0, messageId: "q1"),
            Message("u2", "back now", minutes: 130, messageId: "a1", replyTo: "q1"),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, TestUsers.AliceAndBob(), AnswerWindow);

        // Assert
        statistics.AnsweredPercentage.Should().Be(0, "the reply lands past the 45-minute answer window");
        statistics.ReplyAnsweredPercentage.Should().Be(100);
        statistics.UsersResults.Single(r => r.UserId == "u2").ReplyAnswersGiven.Should().Be(1);
    }

    [Fact]
    public void SelfReplyToOwnQuestion_DoesNotCountAsReplyAnswered()
    {
        // Arrange
        var messages = new[]
        {
            Message("u1", "what time?", minutes: 0, messageId: "q1"),
            Message("u1", "nevermind", minutes: 1, messageId: "a1", replyTo: "q1"),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, TestUsers.AliceAndBob(), AnswerWindow);

        // Assert
        statistics.TotalQuestions.Should().Be(1);
        statistics.ReplyAnsweredPercentage.Should().Be(0);
        statistics.UsersResults.Single(r => r.UserId == "u1").ReplyAnswersGiven.Should().Be(0);
    }

    [Fact]
    public void MultipleRepliersToOneQuestion_CountQuestionOnce_AndCreditEachAnswererOnce()
    {
        // Arrange
        var users = TestUsers.AliceBobCara();
        var messages = new[]
        {
            Message("u1", "who's in?", minutes: 0, messageId: "q1"),
            Message("u2", "me", minutes: 1, messageId: "a1", replyTo: "q1"),
            Message("u3", "me too", minutes: 2, messageId: "a2", replyTo: "q1"),
            Message("u2", "yep still in", minutes: 3, messageId: "a3", replyTo: "q1"),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, users, AnswerWindow);

        // Assert
        statistics.TotalQuestions.Should().Be(1);
        statistics.ReplyAnsweredPercentage.Should().Be(100);
        statistics.UsersResults.Single(r => r.UserId == "u2").ReplyAnswersGiven.Should().Be(1);
        statistics.UsersResults.Single(r => r.UserId == "u3").ReplyAnswersGiven.Should().Be(1);
        statistics.UsersResults.Single(r => r.UserId == "u1").ReplyAnswersGiven.Should().Be(0);
    }

    [Fact]
    public void ReplyToADuplicatedId_AnswersItsEarliestMessage_NotALaterQuestionOfTheSameId()
    {
        // Arrange — a late message took the id of an earlier one, as in an import that numbers it the previous id + 1.
        var users = TestUsers.AliceBobCara();
        var messages = new[]
        {
            Message("u1", "nice weather today", minutes: 0, messageId: "m1"),
            Message("u2", "who brings the snacks?", minutes: 60, messageId: "m1"),
            Message("u3", "I will", minutes: 120, messageId: "m2", replyTo: "m1"),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, users, AnswerWindow);

        // Assert
        statistics.TotalQuestions.Should().Be(1);
        statistics.ReplyAnsweredPercentage.Should().Be(0);
        statistics.UsersResults.Single(r => r.UserId == "u3").ReplyAnswersGiven.Should().Be(0);
    }

    [Fact]
    public void ReplyToADuplicatedId_WhoseEarliestMessageIsTheQuestion_AnswersIt()
    {
        // Arrange
        var users = TestUsers.AliceBobCara();
        var messages = new[]
        {
            Message("u1", "who's in?", minutes: 0, messageId: "m1"),
            Message("u2", "a late line", minutes: 1, messageId: "m1"),
            Message("u3", "me", minutes: 2, messageId: "m2", replyTo: "m1"),
        };

        // Act
        var statistics = new DialogQuestionStatistics(messages, users, AnswerWindow);

        // Assert
        statistics.ReplyAnsweredPercentage.Should().Be(100);
        statistics.UsersResults.Single(r => r.UserId == "u3").ReplyAnswersGiven.Should().Be(1);
    }

    private static Message Message(string fromId, string text, int minutes) =>
        Message(fromId, text, BaseDate.AddMinutes(minutes));

    private static Message Message(string fromId, string text, int minutes, string messageId, string? replyTo = null) => new()
    {
        MessageId = messageId,
        FromId = fromId,
        Date = BaseDate.AddMinutes(minutes),
        Text = text,
        ReplyToMessageId = replyTo,
    };

    private static Message MemberEvent(int minutes) => new()
    {
        MessageId = Guid.NewGuid().ToString(),
        Date = BaseDate.AddMinutes(minutes),
        ServiceAction = new MessageServiceAction { Type = MembershipEventType.Joined },
    };

    private static Message Message(string fromId, string text, DateTime date) => new()
    {
        MessageId = Guid.NewGuid().ToString(),
        FromId = fromId,
        Date = date,
        Text = text,
    };
}
