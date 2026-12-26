using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class ReactionInsightsTabComponent : StatisticsTabBase, IGroupOnlyTab
{
    public sealed record FanRow(string UserId, string Name, int Count);

    protected InteractionNetworkStatistics Network => Statistics.InteractionNetwork;
    protected InfluenceStatistics Influence => Statistics.Influence;

    protected int AttributedReactions => Network.AttributedReactions;
    protected int TotalReactions => Network.AttributedReactions + Network.UnattributedReactions;
    protected double AttributedShare => TotalReactions > 0 ? (double)AttributedReactions / TotalReactions : 0;

    /// <summary>One attributed reaction is enough for every section: it has a fan, a pair and a giver.</summary>
    protected bool HasReactorData => AttributedReactions > 0;

    protected bool IsPartialCoverage => HasReactorData && AttributedReactions < TotalReactions;

    private string SourceGaps => AppState.Services.DataProvider?.Profile.UnattributedReactions is { } gaps ? $"{gaps}, and " : string.Empty;

    protected string CoverageMessage => IsPartialCoverage
        ? $"{NumberFormat.Integer(AttributedReactions)} of {NumberFormat.Integer(TotalReactions)} reactions are " +
          $"attributed to a member ({NumberFormat.Percent(AttributedShare)}). The rest stay unattributed: {SourceGaps}" +
          $"a reaction from someone who posted nothing {ShownPeriod.InPeriodOr("in the loaded history")} " +
          "or to one's own message is left out."
        : AttributedReactions == 1
            ? "The only reaction is attributed to a member."
            : $"All {NumberFormat.Quantity(AttributedReactions, "reaction")} are attributed to a member.";

    protected string NoDataMessage => $"No reaction {InChatOrPeriod} is attributed to a member.";

    protected MemberMatrixModel ReactionMatrix =>
        GetOrCompute(nameof(ReactionMatrix), () => BuildEdgeMatrix(Network.ReactionEdges));

    protected string? ReactionMatrixCaption => OmittedMembersCaption(ReactionMatrix, (shown, total) =>
        $"Showing the {shown} of {total} members most active in reactions. Rows react to columns; the rightmost column " +
        "totals every reaction a row's member gave, to the members not shown too.");

    protected IReadOnlyList<InteractionEdge> ReactionEdges => Network.ReactionEdges;

    protected static string ReactionsText(int count) => NumberFormat.Quantity(count, "reaction");

    private const string KnownReactorsOnly = "Only reactions with a known reactor are drawn.";

    protected static readonly string ReactionNetworkReading = NetworkReading.Graph(
        NetworkReading.Arrows("the member who reacted", "the author of the message", "reactor's", "reactions") + " " + KnownReactorsOnly);

    protected static string ReactionChordReading(bool leavesMembersOut) =>
        NetworkReading.DirectedChord("reactions given and received", leavesMembersOut, "reacted", "reactions", KnownReactorsOnly);

    /// <summary>The member the reader last chose, for the tab a new period creates; the one with the most reactions
    /// until then, and where nobody reacted to the chosen one.</summary>
    protected string? SelectedMemberId
    {
        get => MemberOption.KeptOrFirst(MemberOptions, CardView(string.Empty));
        set
        {
            if (value is not null && value != SelectedMemberId)
                KeepCardView(value);
        }
    }

    protected override IReadOnlyList<MemberOption> MemberOptions => GetOrCompute(nameof(MemberOptions), () =>
        (IReadOnlyList<MemberOption>)UsersStatistics
            .Where(user => Network.ReactionsReceivedBy(user) > 0)
            .OrderByDescending(user => Network.ReactionsReceivedBy(user))
            .ThenBy(ResolveMemberId, StringComparer.Ordinal)
            .Select(user => new MemberOption(
                ResolveMemberId(user),
                $"{GroupPresentationContext.ResolveMemberName(user)} ({NumberFormat.Integer(Network.ReactionsReceivedBy(user))})"))
            .ToList());

    protected IReadOnlyList<FanRow> TopFans => GetOrCompute($"{nameof(TopFans)}:{SelectedMemberId}", () =>
    {
        var result = SelectedMemberId is null ? null : Influence.ResultByUserId.GetValueOrDefault(SelectedMemberId);
        return (IReadOnlyList<FanRow>)(result?.TopFans
            .Select(fan => new FanRow(fan.UserId, ResolveUserName(fan.UserId), fan.Count))
            .ToList() ?? []);
    });

    protected IReadOnlyList<ReciprocityPairRow> ReactionPairs => GetOrCompute(nameof(ReactionPairs), () =>
        ReciprocityPairRow.TopOf(Network.ReactionPairs, ResolveUserName));

    protected GroupBreakdown GiversBreakdown => BuildBreakdown(
        nameof(GiversBreakdown),
        rankMetric: user => Network.ReactionsGivenBy(user),
        columns:
        [
            BreakdownColumn.Sum("Given", user => Network.ReactionsGivenBy(user)),
            BreakdownColumn.Sum("Received (attributed)", user => Network.ReactionsReceivedBy(user)),
            new BreakdownColumn("Given ÷ received",
                members => members.Count == 1 ? GivenRatioText(members[0]) : BreakdownColumn.BlankCell,
                Hint: GivenRatioHint,
                SortValue: GivenRatio),
            new BreakdownColumn("Most given",
                members => members.Count == 1 ? MostGivenText(members[0]) : BreakdownColumn.BlankCell),
        ]);

    private const string GivenRatioHint =
        "Reactions given ÷ reactions received, both only those with a known reactor: above 1× the member reacts more " +
        "than others react to them. A member no one reacted to has no ratio.";

    private double? GivenRatio(UserMessagesStatistics member) => Network.ReactionsReceivedBy(member) is > 0 and var received
        ? (double)Network.ReactionsGivenBy(member) / received
        : null;

    private string GivenRatioText(UserMessagesStatistics member) => GivenRatio(member) is { } ratio
        ? NumberFormat.Times(ratio)
        : Placeholder.Missing;

    private string MostGivenText(UserMessagesStatistics member) => Statistics.GivenReactions is { } given
        ? ReactionLabel.Ranked(given.Of(ResolveMemberId(member)).MostGiven(StatisticsDisplayConstants.Reactions.MostGivenShown))
        : Placeholder.Missing;
}
