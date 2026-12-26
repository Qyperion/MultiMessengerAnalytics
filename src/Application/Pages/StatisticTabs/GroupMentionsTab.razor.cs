using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class GroupMentionsTabComponent : StatisticsTabBase, IGroupOnlyTab
{
    protected InteractionNetworkStatistics Network => Statistics.InteractionNetwork;

    protected IReadOnlyList<InteractionEdge> MentionEdges => Network.MentionEdges;

    protected bool HasMentionEdges => MentionEdges.Count > 0;
    protected int UnresolvedMentions => Network.UnresolvedMentions;

    protected static readonly string MentionNetworkReading = NetworkReading.Graph(
        NetworkReading.Arrows("the member who wrote the @mention", "the one mentioned", "writer's", "mentions"));

    protected static string MentionChordReading(bool leavesMembersOut) =>
        NetworkReading.DirectedChord("@mentions written and received", leavesMembersOut, "wrote the @mention", "mentions");

    protected static string MentionsText(int count) => NumberFormat.Quantity(count, "mention");

    protected string UnresolvedMentionsMessage =>
        $"{NumberFormat.Quantity(UnresolvedMentions, "@mention")} could not be matched to a participant and {(UnresolvedMentions == 1 ? "is" : "are")} excluded — the handle is " +
        "unknown or the member has no resolvable @username.";

    protected GroupBreakdown MentionBreakdown => BuildBreakdown(
        nameof(MentionBreakdown),
        rankMetric: user => Network.MentionsReceivedBy(user) + Network.MentionsSentBy(user),
        columns:
        [
            BreakdownColumn.Sum("Mentions received", user => Network.MentionsReceivedBy(user)),
            BreakdownColumn.Sum("Mentions sent", user => Network.MentionsSentBy(user)),
        ]);
}
