namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class GroupInvitesTabComponent : StatisticsTabBase, IGroupOnlyTab
{
    public sealed record TopInviterRow(int Rank, string UserId, string Name, int InvitedCount);

    public sealed record InviteEdgeRow(
        string InviteeId, string InviteeName, string InviterId, string InviterName, DateTime? Joined);

    protected int LongestInviteChain => Statistics.InviteGraph.LongestChainLength;

    protected IReadOnlyList<TopInviterRow> TopInviters => GetOrCompute(nameof(TopInviters), () =>
        (IReadOnlyList<TopInviterRow>)Statistics.InviteGraph.TopInviters
            .Select((inviter, index) => new TopInviterRow(
                index + 1, inviter.UserId, ResolveMemberOrRosterName(inviter.UserId), inviter.InvitedCount))
            .ToList());

    protected IReadOnlyList<InviteEdgeRow> InviteEdges => GetOrCompute(nameof(InviteEdges), () =>
        (IReadOnlyList<InviteEdgeRow>)Statistics.InviteGraph.Edges
            .Select(edge => new InviteEdgeRow(
                edge.InviteeUserId, ResolveMemberOrRosterName(edge.InviteeUserId),
                edge.InviterUserId, ResolveMemberOrRosterName(edge.InviterUserId),
                edge.JoinedDate is { } joined ? DayOf(joined) : null))
            .ToList());
}
