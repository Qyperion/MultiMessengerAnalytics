using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Meaningful only for group dialogs: callers gate on participant count. A member is an arc as long as the
/// interactions they sent and received among the members shown, and each direction of a pair is a ribbon of its own
/// in the sender's color. An undirected network has one ribbon per pair, shaded from one member's color to the
/// other's.</summary>
public class InteractionChordComponent : ComponentBase
{
    public const int ChartHeightPx = 600;

    /// <summary>Follows a count once the busiest members alone are drawn, so it is not read as the member's total.</summary>
    public static string AmongShown(bool leavesMembersOut) => leavesMembersOut ? " among the members shown" : "";

    protected static readonly string ChartHeight = CssPx.Of(ChartHeightPx);

    private const string RingInnerRadius = "74%";
    private const string RingOuterRadius = "79%";
    private const double FullTurnDegrees = 360;
    private const double WidestGapDegrees = 2;

    // With many members the gaps would otherwise take the ring from the arcs.
    private const double MostGapDegreesInAll = 90;
    private const double SmallestArcDegrees = 1;

    private const double RibbonOpacity = 0.4;
    private const double FocusedRibbonOpacity = 0.8;

    private const int LabelFontSize = 13;

    /// <summary>Under this many ribbons a chord is a ring of two or three halves, one ribbon filling each: it shows
    /// nothing the table beside it does not, and reads as a broken chart.</summary>
    public const int MinRibbons = 5;

    [Parameter, EditorRequired] public InteractionNetworkSelection Network { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlyDictionary<string, string> UserNames { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyDictionary<string, string> UserColors { get; set; } = default!;

    /// <summary>A count with its noun, "5 replies".</summary>
    [Parameter, EditorRequired] public Func<int, string> CountText { get; set; } = default!;

    /// <summary>True when an edge joins two members without running from one to the other; each pair then comes as
    /// one edge.</summary>
    [Parameter] public bool Undirected { get; set; }

    /// <summary>What a member did with the interactions that run from them: replies and mentions are sent, reactions
    /// are given.</summary>
    [Parameter] public string OutgoingVerb { get; set; } = SentVerb;

    public const string SentVerb = "sent";

    protected ChartOptions? Options { get; private set; }

    // The count of the pairs, not of what they shared: a session of three counts in every pair of them.
    protected string TooFewRibbonsText
    {
        get
        {
            int pairs = Network.Edges.DistinctBy(PairKey).Count();
            return pairs == 1
                ? "1 pair is too few for a chord; Graph draws it."
                : $"{NumberFormat.Integer(pairs)} pairs are too few for a chord; Graph draws them.";
        }
    }

    private static (string First, string Second) PairKey(InteractionEdge edge) =>
        string.CompareOrdinal(edge.FromUserId, edge.ToUserId) <= 0 ? (edge.FromUserId, edge.ToUserId) : (edge.ToUserId, edge.FromUserId);

    private readonly ReferenceCached<
        (InteractionNetworkSelection Network, IReadOnlyDictionary<string, string> Names, IReadOnlyDictionary<string, string> Colors, bool Undirected, string Verb),
        ChartOptions?> _options = new();

    // Each new option is a new setOption, so an unrelated parent re-render keeps the drawn one.
    protected override void OnParametersSet() => Options = _options.Get(
        (Network, UserNames, UserColors, Undirected, OutgoingVerb), _ => Network.Edges.Count < MinRibbons ? null : Build());

    private ChartOptions Build()
    {
        var sent = new Dictionary<string, int>(StringComparer.Ordinal);
        var received = new Dictionary<string, int>(StringComparer.Ordinal);
        var linkedMembers = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var edge in Network.Edges)
        {
            sent[edge.FromUserId] = sent.GetValueOrDefault(edge.FromUserId) + edge.Count;
            received[edge.ToUserId] = received.GetValueOrDefault(edge.ToUserId) + edge.Count;
            linkedMembers[edge.FromUserId] = linkedMembers.GetValueOrDefault(edge.FromUserId) + 1;
            linkedMembers[edge.ToUserId] = linkedMembers.GetValueOrDefault(edge.ToUserId) + 1;
        }

        // A member with no edge among the members shown would still take the smallest arc.
        List<string> memberIds = [.. Network.MemberIds.Where(id => sent.ContainsKey(id) || received.ContainsKey(id))];
        double gap = Math.Min(WidestGapDegrees, MostGapDegreesInAll / memberIds.Count);

        // ECharts' own minAngle takes what the small arcs lack from the first ones, the busiest members', down to the
        // smallest arc: a floor under the values takes it from every arc by its length. An edge counts at both its ends.
        double smallestValue = 2 * Network.Edges.Sum(edge => (double)edge.Count)
            * SmallestArcDegrees / (FullTurnDegrees - gap * memberIds.Count);
        double ArcValue(string id) => Math.Max(sent.GetValueOrDefault(id) + received.GetValueOrDefault(id), smallestValue);

        return new ChartOptions
        {
            // Each arc and ribbon brings its own text.
            Tooltip = new TooltipOption(),
            Series = new ChordSeriesOption
            {
                Radius = [RingInnerRadius, RingOuterRadius],
                Center = ["50%", "50%"],
                PadAngle = gap,
                Data =
                [
                    .. memberIds.Select(id => (ChordSeriesOptionDataItem?)Arc(id, ArcValue(id), Undirected
                        ? SharedArcTooltip(id, sent.GetValueOrDefault(id) + received.GetValueOrDefault(id), linkedMembers[id])
                        : ArcTooltip(id, sent.GetValueOrDefault(id), received.GetValueOrDefault(id)))),
                ],
                Links = [.. Network.Edges.Select(Ribbon)],
                Label = new ChordNodeLabelOption { Show = true, Color = ChartNeutrals.Label, FontSize = LabelFontSize },
                LabelLayout = new LabelLayoutOption { HideOverlap = true },
                LineStyle = new ChordEdgeLineStyleOption { Color = Undirected ? "gradient" : "source", Opacity = RibbonOpacity },
                Emphasis = new ChordSeriesOptionEmphasis
                {
                    Focus = "adjacency",
                    LineStyle = new LineStyleOption { Opacity = FocusedRibbonOpacity },
                },
            },
        };
    }

    // Linked by id: two members may share a display name.
    private ChordNodeItemOption Arc(string userId, double value, string tooltip) => new()
    {
        Id = userId,
        Name = NameOf(userId),
        Value = value,
        ItemStyle = new ChordItemStyleOption { Color = ColorOf(userId) },
        Label = new ChordNodeLabelOption { Show = UserColorsPalette.HasOwnColor(UserColors, userId) },
        Tooltip = new TooltipOption { Formatter = tooltip },
    };

    private ChordEdgeItemOption Ribbon(InteractionEdge edge) => new()
    {
        Source = edge.FromUserId,
        Target = edge.ToUserId,
        Value = edge.Count,
        Tooltip = new TooltipOption { Formatter = $"{EChartTooltipText.Of(PairOf(edge))}: <b>{EChartTooltipText.Of(CountText(edge.Count))}</b>" },
    };

    private string PairOf(InteractionEdge edge) => Undirected
        ? $"{NameOf(edge.FromUserId)} {EChartTooltipText.PairSign} {NameOf(edge.ToUserId)}"
        : $"{NameOf(edge.FromUserId)} → {NameOf(edge.ToUserId)}";

    private string ArcTooltip(string userId, int sentCount, int receivedCount) =>
        $"<b>{EChartTooltipText.Of(NameOf(userId))}</b><br/>{EChartTooltipText.Of(CountText(sentCount))} {OutgoingVerb} · " +
        $"{NumberFormat.Integer(receivedCount)} received{AmongShown(Network.LeavesMembersOut)}";

    // Each pair of the member is counted once, so what the member shared with two others at a time adds twice.
    private string SharedArcTooltip(string userId, int count, int memberCount) =>
        $"<b>{EChartTooltipText.Of(NameOf(userId))}</b><br/>{EChartTooltipText.Of(CountText(count))} with " +
        $"{NumberFormat.Quantity(memberCount, "member")}{AmongShown(Network.LeavesMembersOut)}";

    private string NameOf(string userId) => MemberDisplayName.FromMap(UserNames, userId);

    private string ColorOf(string userId) => UserColorsPalette.MemberColorOrAggregate(UserColors, userId);
}
