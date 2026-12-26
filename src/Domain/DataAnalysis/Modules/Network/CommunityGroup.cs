namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

/// <param name="InternalReplyCount">Replies both ways strictly inside the cluster.</param>
/// <param name="OutsideReplyCount">Replies both ways between a member of the cluster and one outside it. May be the larger
/// count: a cluster holds more replies than chance would keep in it, not more than its members trade with the rest.</param>
public sealed record CommunityGroup(IReadOnlyList<string> MemberIds, int InternalReplyCount, int OutsideReplyCount);
