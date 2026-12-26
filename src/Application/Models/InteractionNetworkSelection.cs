using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

namespace MultiMessengerAnalytics.Application.Models;

public enum InteractionNetworkScope
{
    TopMembers,
    AllMembers,
}

public enum InteractionNetworkLook
{
    Chord,
    Graph,
}

/// <summary>The members a network view draws, busiest first, and the edges that run among them.</summary>
/// <param name="CanLimitMembers">False when the network is small enough that both scopes show the same members.</param>
/// <param name="LeavesMembersOut">True when the top members are shown, so their edges with the rest are left out.</param>
public sealed record InteractionNetworkSelection(
    IReadOnlyList<string> MemberIds, IReadOnlyList<InteractionEdge> Edges, bool CanLimitMembers, bool LeavesMembersOut)
{
    public static InteractionNetworkSelection Of(
        IReadOnlyList<InteractionEdge> edges, IReadOnlyDictionary<string, int> memberWeights, InteractionNetworkScope scope)
    {
        var memberIds = edges
            .SelectMany(edge => new[] { edge.FromUserId, edge.ToUserId })
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(id => memberWeights.GetValueOrDefault(id))
            .ThenBy(id => id, StringComparer.Ordinal)
            .ToList();

        int memberLimit = StatisticsDisplayConstants.Interactions.GraphTopMembers;
        bool canLimitMembers = memberIds.Count > memberLimit;
        if (!canLimitMembers || scope == InteractionNetworkScope.AllMembers)
            return new InteractionNetworkSelection(memberIds, edges, canLimitMembers, LeavesMembersOut: false);

        var shownIds = memberIds.Take(memberLimit).ToList();
        var shown = shownIds.ToHashSet(StringComparer.Ordinal);
        return new InteractionNetworkSelection(
            shownIds,
            [.. edges.Where(edge => shown.Contains(edge.FromUserId) && shown.Contains(edge.ToUserId))],
            canLimitMembers,
            LeavesMembersOut: true);
    }
}
