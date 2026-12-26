using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Network;

public sealed class NetworkStructureStatisticsTests
{
    [Fact]
    public void TwoCliquesJoinedByAWeakBridge_YieldTwoCommunities_AndBridgeEndpointsTopBetweenness()
    {
        // Each triangle pair weighs 4 (two replies each way); the bridge c→d weighs 1.

        // Arrange & Act
        var structure = StructureOf(ReplyGraphs.TwoTrianglesBridgedByCd());

        // Assert
        structure.Communities.Should().HaveCount(2);
        structure.Communities[0].MemberIds.Should().Equal("a", "b", "c");
        structure.Communities[1].MemberIds.Should().Equal("d", "e", "f");
        structure.Communities.Should().OnlyContain(community => community.InternalReplyCount == 12 && community.OutsideReplyCount == 1);
        structure.UnconnectedMemberIds.Should().BeEmpty();

        var topTwo = structure.BetweennessByUserId
            .OrderByDescending(entry => entry.Value)
            .Take(2)
            .Select(entry => entry.Key);
        topTwo.Should().BeEquivalentTo(["c", "d"]);
        structure.BetweennessByUserId["c"].Should().BeGreaterThan(structure.BetweennessByUserId["a"]);
    }

    [Fact]
    public void RepliesWithOtherMembers_CountBothWays_AndMayOutnumberTheInternalOnes()
    {
        // Arrange — "hub" and "friend" trade 3 replies, while hub trades 6 with members of two busier pairs.
        var structure = BuildStructure(
            ["a", "b", "c", "d", "friend", "hub"],
            ("a", "b", 20), ("c", "d", 20),
            ("friend", "hub", 3),
            ("hub", "a", 2), ("a", "hub", 1), ("hub", "c", 1), ("d", "hub", 2));

        // Act
        var community = structure.Communities.Should().ContainSingle(group => group.MemberIds.Contains("hub")).Which;

        // Assert
        community.MemberIds.Should().Equal("friend", "hub");
        community.InternalReplyCount.Should().Be(3);
        community.OutsideReplyCount.Should().Be(6);
    }

    [Fact]
    public void PathGraph_MiddleNodeHasFullBetweenness_EndpointsZero()
    {
        // Arrange & Act
        var structure = BuildStructure(["a", "b", "c"], ("a", "b", 1), ("b", "c", 1));

        // Assert
        structure.BetweennessByUserId["b"].Should().BeApproximately(1.0, 1e-9);
        structure.BetweennessByUserId["a"].Should().Be(0.0);
        structure.BetweennessByUserId["c"].Should().Be(0.0);
    }

    [Fact]
    public void Reciprocity_ComputesBalance_CanonicalOrder_AndRanksByTotal()
    {
        // Arrange & Act
        var structure = BuildStructure(
            ["a", "b", "c"],
            ("a", "b", 5), ("b", "a", 5),   // perfectly mutual, total 10
            ("a", "c", 5),                   // one-sided, total 5
            ("b", "c", 3), ("c", "b", 1));   // lopsided, total 4

        structure.Pairs.Should().HaveCount(3);

        // Assert
        structure.Pairs[0].Should().Be(new PairLink("a", "b", 5, 5, 10, 1.0));
        structure.Pairs[1].Should().Be(new PairLink("a", "c", 5, 0, 5, 0.0));

        var bc = structure.Pairs[2];
        bc.UserAId.Should().Be("b");
        bc.UserBId.Should().Be("c");
        bc.AtoB.Should().Be(3);
        bc.BtoA.Should().Be(1);
        bc.Total.Should().Be(4);
        bc.Balance.Should().BeApproximately(1.0 / 3.0, 1e-9);
    }

    [Fact]
    public void SameInputTwice_ProducesIdenticalOutput()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(20);
        var network = AnalysisModules.InteractionNetwork(messages, users);

        var first = new NetworkStructureStatistics(network, users);

        // Act
        var second = new NetworkStructureStatistics(network, users);

        // Assert
        Projected(first.Communities).Should().Equal(Projected(second.Communities));
        first.UnconnectedMemberIds.Should().Equal(second.UnconnectedMemberIds);
        first.Pairs.Should().Equal(second.Pairs);
        first.BetweennessByUserId.Should().Equal(second.BetweennessByUserId);

        static IEnumerable<(string, int, int)> Projected(IReadOnlyList<CommunityGroup> communities) =>
            communities.Select(c => (string.Join(",", c.MemberIds), c.InternalReplyCount, c.OutsideReplyCount)).ToList();
    }

    [Fact]
    public void TwoParticipants_DegenerateToOneCommunity_OnePair_ZeroBetweenness()
    {
        // Arrange & Act
        var structure = BuildStructure(["a", "b"], ("a", "b", 3));

        // Assert
        structure.Communities.Should().ContainSingle();
        structure.Communities[0].MemberIds.Should().Equal("a", "b");
        structure.UnconnectedMemberIds.Should().BeEmpty();
        structure.Pairs.Should().ContainSingle();
        structure.BetweennessByUserId.Values.Should().OnlyContain(value => value == 0.0);
    }

    [Fact]
    public void EmptyReplyGraph_LeavesEverybodyUnconnected_WithoutThrowing()
    {
        // Arrange & Act
        var structure = BuildStructure(["a", "b", "c"]);

        // Assert
        structure.Communities.Should().BeEmpty();
        structure.UnconnectedMemberIds.Should().Equal("a", "b", "c");
        structure.Pairs.Should().BeEmpty();
        structure.BetweennessByUserId.Keys.Should().BeEquivalentTo(["a", "b", "c"]);
        structure.BetweennessByUserId.Values.Should().OnlyContain(value => value == 0.0);
    }

    [Fact]
    public void PrivateDialog_StructureBuilds_WithoutThrowing()
    {
        // Arrange
        var (messages, users) = CharacterizationDialog.Build();
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Act
        var act = () => new NetworkStructureStatistics(network, users);

        // Assert
        act.Should().NotThrow();
    }

    private static NetworkStructureStatistics BuildStructure(
        string[] userIds, params (string From, string To, int Count)[] edges)
        => StructureOf(ReplyGraphs.Build(userIds, edges));

    private static NetworkStructureStatistics StructureOf((List<Message> Messages, List<User> Users) corpus)
        => new(AnalysisModules.InteractionNetwork(corpus.Messages, corpus.Users), corpus.Users);
}
