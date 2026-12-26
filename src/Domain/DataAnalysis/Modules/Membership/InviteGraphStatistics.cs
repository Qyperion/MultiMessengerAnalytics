using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

public sealed record InviteEdge(string InviterUserId, string InviteeUserId, DateTime? JoinedDate);

public sealed record InviterResult(string UserId, int InvitedCount);

/// <summary>Today's roster only: members who left take their edges with them; no invite history.</summary>
public sealed class InviteGraphStatistics
{
    public IReadOnlyList<InviteEdge> Edges { get; } = [];

    public IReadOnlyList<InviterResult> TopInviters { get; } = [];

    /// <summary>In members: an inviter and their invitee count as 2.</summary>
    public int LongestChainLength { get; }

    public InviteGraphStatistics(IReadOnlyCollection<ChatMember> roster)
    {
        ArgumentNullException.ThrowIfNull(roster);

        Edges = roster
            .Where(member => !string.IsNullOrEmpty(member.UserId)
                && !string.IsNullOrEmpty(member.InviterUserId)
                && !string.Equals(member.InviterUserId, member.UserId, StringComparison.Ordinal))
            .OrderBy(member => member.JoinedDate ?? DateTime.MinValue)
            .ThenBy(member => member.UserId, StringComparer.Ordinal)
            // The Where above already dropped members without an inviter.
            .Select(member => new InviteEdge(member.InviterUserId!, member.UserId, member.JoinedDate))
            .ToList();

        TopInviters = Edges
            .GroupBy(edge => edge.InviterUserId, StringComparer.Ordinal)
            .Select(group => new InviterResult(group.Key, group.Count()))
            .OrderByDescending(result => result.InvitedCount)
            .ThenBy(result => result.UserId, StringComparer.Ordinal)
            .ToList();

        LongestChainLength = ComputeLongestChain(Edges);
    }

    // The roster keeps only the latest inviter, so a member re-added by their own invitee closes a loop; the walk
    // stops at the first member it meets again.
    private static int ComputeLongestChain(IReadOnlyList<InviteEdge> edges)
    {
        if (edges.Count == 0)
            return 0;

        var inviterOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var edge in edges)
            inviterOf.TryAdd(edge.InviteeUserId, edge.InviterUserId);

        return inviterOf.Keys.Max(invitee =>
        {
            var chain = new HashSet<string>(StringComparer.Ordinal) { invitee };
            var member = invitee;
            while (inviterOf.TryGetValue(member, out var inviter) && chain.Add(inviter))
                member = inviter;
            return chain.Count;
        });
    }
}
