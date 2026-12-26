using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Collections.Concurrent;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Dialog;

// To regenerate after an intentional change, flip the expectations to sentinels, run once and paste the actuals back.
public sealed class GroupCharacterizationSnapshotTests
{
    private static readonly ConcurrentDictionary<int, DialogAnalysisResult> Cache = new();

    private static DialogAnalysisResult Build(int userCount) =>
        Cache.GetOrAdd(userCount, count =>
        {
            // Mention text replaces some bodies but adds no messages, so counts match the mention-free fixture.
            var (messages, users) = GroupConversation.Build(count, includeMentions: true);
            return new DialogAnalysisResult($"group-{count}", $"Group of {count}", messages, users,
                new StatisticsConfiguration(), DialogKind.Group);
        });

    private static IReadOnlyList<int> TopAuthorMessageCounts(DialogAnalysisResult stats, int take) =>
        stats.UsersStatistics
            .Where(user => user.User is not null)
            .Select(user => user.CountStatistics.MessagesCount)
            .OrderByDescending(count => count)
            .Take(take)
            .ToList();

    [Fact]
    public void Snapshot_N10()
    {
        // Arrange
        var stats = Build(10);

        // Act
        using var _ = new AssertionScope();

        // Assert
        stats.Messages.Count.Should().Be(414);
        stats.UsersStatistics[0].CountStatistics.MessagesCount.Should().Be(405);
        TopAuthorMessageCounts(stats, 3).Should().Equal(48, 45, 44);
        stats.SessionStatistics.SessionsCount.Should().Be(30);

        stats.InteractionNetwork.TotalReplyInteractions.Should().Be(56);
        stats.InteractionNetwork.TotalMentionInteractions.Should().Be(43);
        stats.InteractionNetwork.UnresolvedMentions.Should().Be(0);

        stats.Influence.TotalReceivedReactions.Should().Be(161);
        stats.Influence.TotalReceivedReplies.Should().Be(56);

        // All C(10,2)=45 pairs co-attend at least once.
        stats.SessionCoAttendance.Pairs.Count.Should().Be(45);
        stats.SessionCoAttendance.Pairs.Sum(pair => pair.SharedSessions).Should().Be(747);
        stats.SessionCoAttendance.Pairs[0].SharedSessions.Should().Be(20);

        stats.MemberEvents.Events.Should().BeEmpty();
    }

    [Fact]
    public void Snapshot_ReactorIdentities_N10()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(10, includeMentions: true, includeReactorIdentities: true);
        var stats = new DialogAnalysisResult("group-10r", "Group of 10", messages, users,
            new StatisticsConfiguration(), DialogKind.Group);

        // Act
        using var _ = new AssertionScope();

        // Reactor ids add/remove no reactions, so the total matches the mention-only N10 snapshot.

        // Assert
        stats.Influence.TotalReceivedReactions.Should().Be(161);

        var network = stats.InteractionNetwork;
        network.AttributedReactions.Should().Be(146);
        network.ReactionEdges.Count.Should().Be(29);

        // Custom-emoji reactors stay hidden, so coverage is genuinely partial.
        (network.AttributedReactions + network.UnattributedReactions).Should().Be(161);
        network.AttributedReactions.Should().BeGreaterThan(0).And.BeLessThan(161);
    }

    [Fact]
    public void Snapshot_N30()
    {
        // Arrange
        var stats = Build(30);

        // Act
        using var _ = new AssertionScope();

        // Assert
        stats.Messages.Count.Should().Be(1206);
        stats.UsersStatistics[0].CountStatistics.MessagesCount.Should().Be(1177);
        TopAuthorMessageCounts(stats, 3).Should().Equal(46, 46, 45);
        stats.SessionStatistics.SessionsCount.Should().Be(30);

        stats.InteractionNetwork.TotalReplyInteractions.Should().Be(167);
        stats.InteractionNetwork.TotalMentionInteractions.Should().Be(125);
        stats.InteractionNetwork.UnresolvedMentions.Should().Be(0);

        stats.Influence.TotalReceivedReactions.Should().Be(506);
        stats.Influence.TotalReceivedReplies.Should().Be(167);

        // All C(30,2)=435 pairs co-attend at least once.
        stats.SessionCoAttendance.Pairs.Count.Should().Be(435);
        stats.SessionCoAttendance.Pairs.Sum(pair => pair.SharedSessions).Should().Be(6568);
        stats.SessionCoAttendance.Pairs[0].SharedSessions.Should().Be(22);

        stats.MemberEvents.Events.Should().BeEmpty();
    }

    [Fact]
    public void Snapshot_N50()
    {
        // Arrange
        var stats = Build(50);

        // Act
        using var _ = new AssertionScope();

        // Assert
        stats.Messages.Count.Should().Be(1998);
        stats.UsersStatistics[0].CountStatistics.MessagesCount.Should().Be(1950);
        TopAuthorMessageCounts(stats, 3).Should().Equal(52, 52, 52);
        stats.SessionStatistics.SessionsCount.Should().Be(27);

        stats.InteractionNetwork.TotalReplyInteractions.Should().Be(275);
        stats.InteractionNetwork.TotalMentionInteractions.Should().Be(207);
        stats.InteractionNetwork.UnresolvedMentions.Should().Be(0);

        stats.Influence.TotalReceivedReactions.Should().Be(854);
        stats.Influence.TotalReceivedReplies.Should().Be(275);

        // All C(50,2)=1225 pairs co-attend at least once.
        stats.SessionCoAttendance.Pairs.Count.Should().Be(1225);
        stats.SessionCoAttendance.Pairs.Sum(pair => pair.SharedSessions).Should().Be(18771);
        stats.SessionCoAttendance.Pairs[0].SharedSessions.Should().Be(20);

        stats.MemberEvents.Events.Should().BeEmpty();
    }
}
