using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Membership;

public sealed class InviteGraphStatisticsTests
{
    private static readonly DateTime Origin = new(2025, 3, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void EmptyRoster_YieldsAnEmptyGraph()
    {
        // Arrange & Act
        var graph = new InviteGraphStatistics([]);

        // Assert
        graph.Edges.Should().BeEmpty();
        graph.TopInviters.Should().BeEmpty();
        graph.LongestChainLength.Should().Be(0);
    }

    [Fact]
    public void RosterWithoutInviterData_YieldsAnEmptyGraph()
    {
        // Arrange
        var roster = new[]
        {
            new ChatMember("creator", null, null, ChatMemberRank.Creator),
            Member("a", joined: Day(1)),
        };

        // Act
        var graph = new InviteGraphStatistics(roster);

        // Assert
        graph.Edges.Should().BeEmpty();
        graph.TopInviters.Should().BeEmpty();
        graph.LongestChainLength.Should().Be(0);
    }

    [Fact]
    public void Edges_OrderByJoinDateThenId_WithDatelessEdgesFirst()
    {
        // Arrange
        var roster = new[]
        {
            Member("late", joined: Day(9), inviter: "creator"),
            Member("b", joined: Day(2), inviter: "creator"),
            Member("a", joined: Day(2), inviter: "b"),
            Member("dateless", joined: null, inviter: "creator"),
        };

        // Act
        var edges = new InviteGraphStatistics(roster).Edges;

        // Assert
        edges.Select(edge => edge.InviteeUserId).Should().Equal("dateless", "a", "b", "late");
    }

    [Fact]
    public void TopInviters_RankByInvitedCount_WithOrdinalIdTieBreak()
    {
        // Arrange
        var roster = new[]
        {
            Member("a", joined: Day(1), inviter: "creator"),
            Member("b", joined: Day(2), inviter: "creator"),
            Member("c", joined: Day(3), inviter: "z"),
            Member("d", joined: Day(4), inviter: "b"),
        };

        // Act
        var topInviters = new InviteGraphStatistics(roster).TopInviters;

        // Assert
        topInviters.Should().Equal(
            new InviterResult("creator", 2),
            new InviterResult("b", 1),
            new InviterResult("z", 1));
    }

    [Fact]
    public void SelfInvites_AreDropped()
    {
        // Arrange
        var roster = new[] { Member("a", joined: Day(1), inviter: "a") };

        // Act
        var graph = new InviteGraphStatistics(roster);

        // Assert
        graph.Edges.Should().BeEmpty();
        graph.LongestChainLength.Should().Be(0);
    }

    [Fact]
    public void LongestChain_CountsMembersAcrossTheForest()
    {
        // creator → a → b (chain of 3) alongside creator → c (chain of 2).

        // Arrange & Act
        var roster = new[]
        {
            Member("a", joined: Day(1), inviter: "creator"),
            Member("b", joined: Day(2), inviter: "a"),
            Member("c", joined: Day(3), inviter: "creator"),
        };

        // Assert
        new InviteGraphStatistics(roster).LongestChainLength.Should().Be(3);
    }

    [Fact]
    public void TwoMembersWhoInvitedEachOther_AreAChainOfTwo()
    {
        // a invited b, then left and was added back by b — the roster keeps only a's latest inviter.

        // Arrange
        var roster = new[]
        {
            Member("a", joined: Day(1), inviter: "b"),
            Member("b", joined: Day(2), inviter: "a"),
        };

        // Act
        var graph = new InviteGraphStatistics(roster);

        // Assert
        graph.LongestChainLength.Should().Be(2);
    }

    [Fact]
    public void ThreeMemberLoop_IsAChainOfThree()
    {
        // Arrange
        var roster = new[]
        {
            Member("a", joined: Day(1), inviter: "c"),
            Member("b", joined: Day(2), inviter: "a"),
            Member("c", joined: Day(3), inviter: "b"),
        };

        // Act
        var graph = new InviteGraphStatistics(roster);

        // Assert
        graph.LongestChainLength.Should().Be(3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public void ChainIntoALoop_CountsEachMemberOnce(int inviteeJoinDay)
    {
        // Arrange — d was invited by a, who invited b and was added back by b.
        var roster = new[]
        {
            Member("d", joined: Day(inviteeJoinDay), inviter: "a"),
            Member("a", joined: Day(3), inviter: "b"),
            Member("b", joined: Day(4), inviter: "a"),
        };

        // Act
        var graph = new InviteGraphStatistics(roster);

        // Assert
        graph.LongestChainLength.Should().Be(3);
    }

    [Fact]
    public void SameInputTwice_ProducesIdenticalOutput()
    {
        // Arrange
        var roster = new[]
        {
            Member("a", joined: Day(1), inviter: "creator"),
            Member("b", joined: Day(1), inviter: "creator"),
            Member("c", joined: Day(2), inviter: "a"),
        };

        var first = new InviteGraphStatistics(roster);

        // Act
        var second = new InviteGraphStatistics(roster);

        // Assert
        first.Edges.Should().Equal(second.Edges);
        first.TopInviters.Should().Equal(second.TopInviters);
        first.LongestChainLength.Should().Be(second.LongestChainLength);
    }

    private static DateTime Day(int offset) => Origin.AddDays(offset);

    private static ChatMember Member(string id, DateTime? joined, string? inviter = null) =>
        new(id, joined, inviter, ChatMemberRank.Member);
}
