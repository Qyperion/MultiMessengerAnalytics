using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class ComparisonColumnsTests
{
    [Fact]
    public void Participants_LeaveTheAggregateOut_AndKeepTheirOrder()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b", "a");

        // Act
        var participants = ComparisonColumns.Participants(stats.UsersStatistics);

        // Assert
        participants.Select(user => user.User?.Id).Should().Equal(
            stats.UsersStatistics.Where(user => user.User is not null).Select(user => user.User?.Id));
        participants.Should().HaveCount(2);
    }

    [Fact]
    public void Aggregate_IsTheWholeDialogEntry()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");

        // Act
        var aggregate = ComparisonColumns.Aggregate(stats.UsersStatistics);

        // Assert
        (aggregate is { User: null, CountStatistics.MessagesCount: 2 }).Should().BeTrue();
    }

    [Fact]
    public void Aggregate_ParticipantsAlone_HaveNone()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");

        // Act & Assert
        ComparisonColumns.Aggregate(ComparisonColumns.Participants(stats.UsersStatistics)).Should().BeNull();
    }

    [Fact]
    public void Aggregate_OfAChatWithOneParticipant_IsLeftOut()
    {
        // Arrange — Saved Messages: the whole chat is its one author.
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "a");

        // Act & Assert
        ComparisonColumns.HasOneParticipant(stats.UsersStatistics).Should().BeTrue();
        ComparisonColumns.Aggregate(stats.UsersStatistics).Should().BeNull();
    }

    [Fact]
    public void HasOneParticipant_IsFalseForTwo()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");

        // Act & Assert
        ComparisonColumns.HasOneParticipant(stats.UsersStatistics).Should().BeFalse();
    }
}
