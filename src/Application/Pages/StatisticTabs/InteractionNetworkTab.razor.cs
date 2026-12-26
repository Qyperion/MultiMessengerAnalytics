using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class InteractionNetworkTabComponent : StatisticsTabBase, IGroupOnlyTab
{
    protected InteractionNetworkStatistics Network => Statistics.InteractionNetwork;

    protected IReadOnlyList<InteractionEdge> ReplyEdges => Network.ReplyEdges;

    protected bool HasReplyEdges => ReplyEdges.Count > 0;

    /// <summary>Null outside a conversation's statistics page.</summary>
    [CascadingParameter(Name = CascadeNames.StatTabLinks)]
    public StatTabLinks? TabLinks { get; set; }

    private const string RepliesIntro =
        "Who replies to whom. Edges are explicit replies (replier → the author they answered); self-replies are excluded.";

    // Mentions and Reactions hide in a group without their data, and the simple view has no sub-tabs at all, so the
    // intro names only the shown ones.
    protected string IntroMessage => (ShowsSubTab(DialogStatTabKeys.GroupMentionsTabKey),
                                      ShowsSubTab(DialogStatTabKeys.ReactionInsightsTabKey)) switch
    {
        (true, true) => $"{RepliesIntro} @mentions are on the Mentions sub-tab, reactions on the Reactions sub-tab.",
        (true, false) => $"{RepliesIntro} @mentions are on the Mentions sub-tab.",
        (false, true) => $"{RepliesIntro} Reactions are on the Reactions sub-tab.",
        (false, false) => RepliesIntro,
    };

    private bool ShowsSubTab(string subTabKey) =>
        !AppState.Settings.HasFlag(UserSettings.SimpleView)
        && TabLinks?.To(DialogStatTabKeys.InteractionsTabKey, subTabKey) is not null;

    protected static readonly string ReplyNetworkReading =
        NetworkReading.Graph(NetworkReading.Arrows("the member who replied", "the one answered", "replier's", "replies"));

    protected static string ReplyChordReading(bool leavesMembersOut) =>
        NetworkReading.DirectedChord("replies sent and received", leavesMembersOut, "replied", "replies");

    protected static string RepliesText(int count) => NumberFormat.Quantity(count, "reply", "replies");

    protected string? ReplyMatrixCaption => OmittedMembersCaption(ReplyMatrix, (shown, total) =>
        $"Showing the {shown} of {total} members most active in replies. Rows reply to columns; the rightmost column " +
        "totals every reply a row's member sent, to the members not shown too.");

    protected GroupBreakdown ReplyDegreeBreakdown => BuildBreakdown(
        nameof(ReplyDegreeBreakdown),
        rankMetric: user => Network.RepliesSentBy(user) + Network.RepliesReceivedBy(user),
        columns:
        [
            BreakdownColumn.Sum("Replies sent", user => Network.RepliesSentBy(user)),
            BreakdownColumn.Sum("Replies received", user => Network.RepliesReceivedBy(user)),
        ]);

    protected static (int First, int Second) SentAndReceived => (0, 1);

    protected MemberMatrixModel ReplyMatrix => GetOrCompute(nameof(ReplyMatrix), () => BuildEdgeMatrix(ReplyEdges));
}
