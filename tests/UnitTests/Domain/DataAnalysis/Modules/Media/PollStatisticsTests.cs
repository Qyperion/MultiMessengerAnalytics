using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Media;

public sealed class PollStatisticsTests
{
    private const int Participants = 4;

    private int _nextId;

    private Message Asked(string from, Poll poll, int day = 1, bool forwarded = false) => new()
    {
        MessageId = $"m{++_nextId}",
        FromId = from,
        Date = new DateTime(2024, 3, day, 12, 0, 0),
        IsForwarded = forwarded,
        Media = new MultiMessengerAnalytics.Domain.Models.Media { Type = MediaType.Poll, Poll = poll },
    };

    private static Poll PollOf(int? totalVoters, params (string Text, int? Voters, bool Chosen)[] options) => new()
    {
        Question = "Tonight?",
        TotalVoters = totalVoters,
        Options = [.. options.Select(option => new PollOption { Text = option.Text, Voters = option.Voters, IsChosen = option.Chosen })],
    };

    [Fact]
    public void NoPoll_HasNoAverages()
    {
        // Act
        var polls = new PollStatistics([], Participants);

        // Assert
        polls.HasPolls.Should().BeFalse();
        polls.AverageTurnout.Should().BeNull();
        polls.AverageAgreement.Should().BeNull();
        polls.ByAuthor.Should().BeEmpty();
    }

    [Fact]
    public void APoll_ReadsItsTurnoutAgainstThoseWhoWrote_AndItsAgreementAsTheVotersBehindTheLeader()
    {
        // Arrange — three of four voted, two of them for "Yes".
        var poll = PollOf(3, ("Yes", 2, true), ("No", 1, false));

        // Act
        var entry = new PollStatistics([Asked("u1", poll)], Participants).Polls.Should().ContainSingle().Subject;

        // Assert
        entry.Turnout.Should().Be(0.75);
        entry.Agreement.Should().BeApproximately(2.0 / 3, 1e-9);
        entry.OwnerChoices.Select(option => option.Text).Should().Equal("Yes");
    }

    [Fact]
    public void APollOfSeveralAnswers_CountsItsAgreementInVoters_NotInVotes()
    {
        // Arrange — four voters cast eight votes; three of the four picked the leader.
        var poll = PollOf(4, ("A", 3, false), ("B", 3, false), ("C", 2, false)) with { IsMultipleChoice = true };

        // Act
        var entry = new PollStatistics([Asked("u1", poll)], Participants).Polls[0];

        // Assert
        entry.Agreement.Should().Be(0.75);
        entry.Turnout.Should().Be(1);
    }

    [Fact]
    public void APollNobodyVotedIn_HasATurnoutOfZero_AndNoAgreement()
    {
        // Arrange
        var poll = PollOf(0, ("Yes", 0, false), ("No", 0, false));

        // Act
        var entry = new PollStatistics([Asked("u1", poll)], Participants).Polls[0];

        // Assert
        entry.Turnout.Should().Be(0);
        entry.Agreement.Should().BeNull();
    }

    [Fact]
    public void APollWithoutResults_HasNeitherTurnoutNorAgreement_AndIsLeftOutOfTheAverages()
    {
        // Arrange
        var withoutResults = PollOf(null, ("Yes", null, false));
        var voted = PollOf(2, ("Yes", 2, false));

        // Act
        var polls = new PollStatistics([Asked("u1", withoutResults), Asked("u1", voted, day: 2)], Participants);

        // Assert
        polls.Polls[1].Turnout.Should().BeNull();
        polls.Polls[1].Agreement.Should().BeNull();
        polls.AverageTurnout.Should().Be(0.5);
        polls.AverageAgreement.Should().Be(1);
    }

    [Fact]
    public void Polls_ComeNewestFirst_AndAForwardedOneIsNotTheChats()
    {
        // Arrange
        Message[] messages =
        [
            Asked("u1", PollOf(1, ("a", 1, false)) with { Question = "first" }, day: 1),
            Asked("u2", PollOf(1, ("a", 1, false)) with { Question = "forwarded" }, day: 2, forwarded: true),
            Asked("u2", PollOf(1, ("a", 1, false)) with { Question = "last" }, day: 3),
        ];

        // Act
        var polls = new PollStatistics(messages, Participants);

        // Assert
        polls.Polls.Select(entry => entry.Poll.Question).Should().Equal("last", "first");
    }

    [Fact]
    public void Counts_TellTheKindsApart_TheAuthors_AndWhereTheOwnerVoted()
    {
        // Arrange
        Message[] messages =
        [
            Asked("u2", PollOf(2, ("a", 2, true)) with { IsClosed = true }),
            Asked("u2", PollOf(2, ("a", 1, false), ("b", 1, false)) with { IsQuiz = true }, day: 2),
            Asked("u1", PollOf(2, ("a", 2, true), ("b", 1, true)) with { IsMultipleChoice = true }, day: 3),
        ];

        // Act
        var polls = new PollStatistics(messages, Participants);

        // Assert
        polls.PollsCount.Should().Be(3);
        polls.ClosedCount.Should().Be(1);
        polls.QuizCount.Should().Be(1);
        polls.MultipleChoiceCount.Should().Be(1);
        polls.OwnerVotedCount.Should().Be(2);
        polls.ByAuthor.Should().Equal(new PollsByAuthor("u2", 2), new PollsByAuthor("u1", 1));
    }
}
