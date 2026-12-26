using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

/// <summary>Replies only: mentions are deliberately left out, replies being the honest interaction signal.</summary>
public sealed class NetworkStructureStatistics
{
    public IReadOnlyList<CommunityGroup> Communities { get; } = [];

    /// <summary>Also holds every community of size one.</summary>
    public IReadOnlyList<string> UnconnectedMemberIds { get; } = [];

    public IReadOnlyList<PairLink> Pairs { get; } = [];

    /// <summary>Unweighted, normalized to [0,1].</summary>
    public IReadOnlyDictionary<string, double> BetweennessByUserId { get; }

    /// <param name="users">Those <paramref name="network"/> was built over: its edges link no one else.</param>
    public NetworkStructureStatistics(InteractionNetworkStatistics network, IReadOnlyCollection<User> users)
    {
        ArgumentNullException.ThrowIfNull(network);
        ArgumentNullException.ThrowIfNull(users);

        var nodes = users
            .ToAttributableUserIds()
            .Order(StringComparer.Ordinal)
            .ToList();

        BetweennessByUserId = nodes.ToDictionary(id => id, _ => 0.0, StringComparer.Ordinal);
        Pairs = PairLink.FoldDirected(network.ReplyEdges);

        if (Pairs.Count == 0)
        {
            UnconnectedMemberIds = nodes;
            return;
        }

        var adjacency = nodes.ToDictionary(
            id => id, _ => new SortedSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var pair in Pairs)
        {
            adjacency[pair.UserAId].Add(pair.UserBId);
            adjacency[pair.UserBId].Add(pair.UserAId);
        }

        BetweennessByUserId = ReplyBetweenness.Of(nodes, adjacency);
        (Communities, UnconnectedMemberIds) = ReplyCommunities.Detect(nodes, adjacency, Pairs);
    }
}
