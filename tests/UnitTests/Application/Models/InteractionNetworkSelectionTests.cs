using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class InteractionNetworkSelectionTests
{
    private static readonly int TopMembers = StatisticsDisplayConstants.Interactions.GraphTopMembers;

    [Fact]
    public void SmallNetwork_ShowsEveryMemberBusiestFirst_AndOffersNoLimit()
    {
        // Arrange
        InteractionEdge[] edges = [new("a", "b", 2), new("c", "a", 1)];
        var weights = new Dictionary<string, int> { ["a"] = 5, ["b"] = 50, ["c"] = 20 };

        // Act
        var selection = InteractionNetworkSelection.Of(edges, weights, InteractionNetworkScope.TopMembers);

        // Assert
        selection.MemberIds.Should().Equal("b", "c", "a");
        selection.Edges.Should().Equal(edges);
        selection.CanLimitMembers.Should().BeFalse();
        selection.LeavesMembersOut.Should().BeFalse();
    }

    [Fact]
    public void MembersOfEqualWeight_AreOrderedById()
    {
        // Arrange
        InteractionEdge[] edges = [new("b", "a", 1), new("c", "a", 1)];

        // Act
        var selection = InteractionNetworkSelection.Of(edges, new Dictionary<string, int>(), InteractionNetworkScope.AllMembers);

        // Assert
        selection.MemberIds.Should().Equal("a", "b", "c");
    }

    [Fact]
    public void LargeNetwork_OfTheTopMembers_KeepsTheBusiestAndOnlyTheEdgesAmongThem()
    {
        // Arrange — a chain of twenty members, the earlier the busier.
        var (edges, weights) = Chain(20);

        // Act
        var selection = InteractionNetworkSelection.Of(edges, weights, InteractionNetworkScope.TopMembers);

        // Assert
        selection.CanLimitMembers.Should().BeTrue();
        selection.LeavesMembersOut.Should().BeTrue();
        selection.MemberIds.Should().Equal(Enumerable.Range(1, TopMembers).Select(Id));
        selection.Edges.Should().Equal(edges.Take(TopMembers - 1));
    }

    [Fact]
    public void LargeNetwork_OfAllMembers_KeepsEveryMemberAndEdge()
    {
        // Arrange
        var (edges, weights) = Chain(20);

        // Act
        var selection = InteractionNetworkSelection.Of(edges, weights, InteractionNetworkScope.AllMembers);

        // Assert
        selection.CanLimitMembers.Should().BeTrue();
        selection.LeavesMembersOut.Should().BeFalse();
        selection.MemberIds.Should().HaveCount(20);
        selection.Edges.Should().Equal(edges);
    }

    private static (InteractionEdge[] Edges, Dictionary<string, int> Weights) Chain(int members) =>
        ([.. Enumerable.Range(1, members - 1).Select(index => new InteractionEdge(Id(index), Id(index + 1), 1))],
            Enumerable.Range(1, members).ToDictionary(Id, index => 100 - index));

    private static string Id(int index) => $"m{index:00}";
}
