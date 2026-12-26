using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class GroupCommunitiesTabComponent : StatisticsTabBase, IGroupOnlyTab
{
    public sealed record MemberChip(string Name, string Color);

    public sealed record CommunityCard(int Index, IReadOnlyList<MemberChip> Members, int InternalReplyCount, int OutsideReplyCount);

    protected const string IntroMessage =
        "Structure read off the reply graph — edges are explicit replies (mentions and reactions are excluded). " +
        "Communities are members who reply to each other more often than their overall reply activity would predict, so a " +
        "busy member may still trade more replies with members outside their community; a pair is “mutual” when both sides " +
        "reply comparably; bridges are members whose removal would most fragment the group.";

    protected NetworkStructureStatistics Structure => Statistics.NetworkStructure;
    protected InteractionNetworkStatistics Network => Statistics.InteractionNetwork;

    protected bool HasReplyEdges => Network.ReplyEdges.Count > 0;

    protected IReadOnlyList<CommunityCard> Communities => GetOrCompute(nameof(Communities), () =>
        (IReadOnlyList<CommunityCard>)Structure.Communities
            .Select((community, index) => new CommunityCard(
                index + 1,
                community.MemberIds.Select(id => new MemberChip(ResolveUserName(id), ColorOfMember(id))).ToList(),
                community.InternalReplyCount,
                community.OutsideReplyCount))
            .ToList());

    protected IReadOnlyList<MemberChip> UnconnectedMembers => GetOrCompute(nameof(UnconnectedMembers), () =>
        (IReadOnlyList<MemberChip>)Structure.UnconnectedMemberIds
            .Select(id => new MemberChip(ResolveUserName(id), UserColorsPalette.Others))
            .ToList());

    protected bool HasUnconnected => UnconnectedMembers.Count > 0;

    protected IReadOnlyList<ReciprocityPairRow> MutualPairs => GetOrCompute(nameof(MutualPairs), () =>
        ReciprocityPairRow.TopOf(Structure.Pairs, ResolveUserName));

    protected string? ShownPairsNote => Structure.Pairs.Count > MutualPairs.Count
        ? $"Shown: the {NumberFormat.Integer(MutualPairs.Count)} pairs with the most replies between them, either way, of {NumberFormat.Integer(Structure.Pairs.Count)}."
        : null;

    protected string BridgesCaption =>
        "Betweenness centrality — members whose removal would most fragment the reply graph. Members with zero betweenness are omitted"
        + (BridgesBreakdown.HasOthers ? "; the value is per member, so the folded Others row shows —." : ".");

    protected GroupBreakdown BridgesBreakdown => BuildBreakdown(
        nameof(BridgesBreakdown),
        rankMetric: Betweenness,
        columns:
        [
            BreakdownColumn.PerMember("Betweenness", user => Betweenness(user), NumberFormat.Decimal3,
                HintOf(MetricKey.Betweenness)),
            BreakdownColumn.Sum("Replies (sent + received)", user => Network.RepliesSentBy(user) + Network.RepliesReceivedBy(user)),
        ]);

    private double Betweenness(UserMessagesStatistics user) =>
        Structure.BetweennessByUserId.GetValueOrDefault(ResolveMemberId(user));
}
