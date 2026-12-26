using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Meaningful only for group dialogs: callers gate on participant count.</summary>
public class InteractionGraphComponent : ComponentBase
{
    public const int ChartHeightPx = 460;

    protected static readonly string ChartHeight = CssPx.Of(ChartHeightPx);

    internal const int VerticalPaddingPx = 30;
    internal const int FrameHeightPx = ChartHeightPx - 2 * VerticalPaddingPx;

    // The padded canvas's width to height on the smallest supported screen, less the labels' room.
    private const double FrameAspect = 3.0;

    private const int ArrowSizePx = 8;

    // Lines run under the names, so a name wears an outline of the card's white: a line crossing it stops short of its
    // letters instead of striking them through. Thinner, the line still shows between the letters of a 13 px name.
    private const int LabelOutlinePx = 6;
    private const int MinSymbolPx = 14;
    private const int SymbolGrowthPx = 46;
    private const int UnweightedSymbolPx = 16;
    private const int MinEdgeWidthPx = 1;
    private const int EdgeWidthGrowthPx = 7;

    // A pair line with no direction fades with its weight, so in a dense network the strong pairs stand out; the
    // curve keeps most of the weak ones almost out of sight.
    private const double MinEdgeOpacity = 0.08;
    private const double MaxEdgeOpacity = 0.8;
    private const double EdgeOpacityCurve = 1.5;

    // Hovering a member blurs every line but theirs to a tenth of its opacity, which would leave a strong pair of
    // others as visible as the member's own faint one; the rest nearly vanish instead.
    private const double BlurredEdgeOpacity = 0.02;
    private const double DirectedEdgeOpacity = 0.6;

    [Parameter, EditorRequired] public InteractionNetworkSelection Network { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlyDictionary<string, int> NodeWeights { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyDictionary<string, string> UserNames { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyDictionary<string, string> UserColors { get; set; } = default!;

    /// <summary>A count with its noun, "5 shared sessions"; names an undirected edge in its tooltip.</summary>
    [Parameter, EditorRequired] public Func<int, string> CountText { get; set; } = default!;

    /// <summary>True when an edge joins two members without running from one to the other: a line without an arrow,
    /// in neither member's color.</summary>
    [Parameter] public bool Undirected { get; set; }

    protected ChartOptions? Options { get; private set; }

    private readonly ReferenceCached<
        (InteractionNetworkSelection Network, IReadOnlyDictionary<string, int> Weights, IReadOnlyDictionary<string, string> Names,
            IReadOnlyDictionary<string, string> Colors, bool Undirected),
        ChartOptions> _options = new();

    // Each new option is a new setOption, so an unrelated parent re-render keeps the drawn one.
    protected override void OnParametersSet() =>
        Options = _options.Get((Network, NodeWeights, UserNames, UserColors, Undirected), _ => Build());

    private ChartOptions Build()
    {
        var nodeIds = Network.MemberIds;
        var indexOf = IndexOf(nodeIds);
        var shownEdges = Network.Edges;
        var positions = LayoutPositions(nodeIds.Count, shownEdges, indexOf);

        int maxWeight = nodeIds.Select(WeightOf).DefaultIfEmpty(1).Max();
        int maxEdge = shownEdges.Select(edge => edge.Count).DefaultIfEmpty(1).Max();
        return ChartOf(
            BuildCategories(nodeIds), BuildNodes(nodeIds, positions, maxWeight), BuildLinks(shownEdges, maxEdge), positions, Undirected);
    }

    private static Dictionary<string, int> IndexOf(IReadOnlyList<string> nodeIds) => nodeIds
        .Select((id, index) => (id, index))
        .ToDictionary(node => node.id, node => node.index, StringComparer.Ordinal);

    private static IReadOnlyList<GraphPoint> LayoutPositions(
        int nodeCount, IReadOnlyList<InteractionEdge> shownEdges, Dictionary<string, int> indexOf) =>
        ForceDirectedLayout.Arrange(
            nodeCount,
            shownEdges.Select(edge => new GraphLink(indexOf[edge.FromUserId], indexOf[edge.ToUserId], edge.Count)).ToList(),
            FrameAspect);

    // A category per member: ECharts colors a "source" edge from the node's category, not its own itemStyle.
    private GraphCategoryItemOption?[] BuildCategories(IReadOnlyList<string> nodeIds) =>
    [
        .. nodeIds.Select(id => new GraphCategoryItemOption
        {
            Name = NameOf(id),
            ItemStyle = new StaticItemStyleOption { Color = ColorOf(id) },
        }),
    ];

    // Linked by id: two members may share a display name.
    private GraphSeriesOptionDataItem?[] BuildNodes(IReadOnlyList<string> nodeIds, IReadOnlyList<GraphPoint> positions, int maxWeight) =>
    [
        .. nodeIds.Select((id, index) => (GraphSeriesOptionDataItem?)new GraphNodeItemOption
        {
            Id = id,
            Name = NameOf(id),
            Category = index,
            Value = WeightOf(id),
            X = GraphPlacement.Coordinate(positions[index].X),
            Y = GraphPlacement.Coordinate(positions[index].Y),
            SymbolSize = SymbolSize(WeightOf(id), maxWeight),
            Label = new SeriesLabelOption { Show = UserColorsPalette.HasOwnColor(UserColors, id) },
        }),
    ];

    private GraphEdgeItemOption?[] BuildLinks(IReadOnlyList<InteractionEdge> shownEdges, int maxEdge) =>
    [
        .. shownEdges.Select(edge => new GraphEdgeItemOption
        {
            Source = edge.FromUserId,
            Target = edge.ToUserId,
            Value = edge.Count,
            LineStyle = new GraphEdgeLineStyleOption
            {
                Width = EdgeWidth(edge.Count, maxEdge),
                Opacity = Undirected ? EdgeOpacity(edge.Count, maxEdge) : null,
            },
            Tooltip = Undirected ? new TooltipOption { Formatter = PairTooltip(edge) } : null,
        }),
    ];

    // ECharts writes an edge as "source > target", which reads as a direction.
    private string PairTooltip(InteractionEdge edge) =>
        $"{EChartTooltipText.Of(NameOf(edge.FromUserId))} {EChartTooltipText.PairSign} " +
        $"{EChartTooltipText.Of(NameOf(edge.ToUserId))}: " +
        $"<b>{EChartTooltipText.Of(CountText(edge.Count))}</b>";

    private static ChartOptions ChartOf(
        GraphCategoryItemOption?[] categories, GraphSeriesOptionDataItem?[] nodes, GraphEdgeItemOption?[] links,
        IReadOnlyList<GraphPoint> positions, bool undirected)
    {
        var series = new GraphSeriesOption
        {
            Layout = "none",
            Categories = categories,
            Roam = true,
            Label = new SeriesLabelOption
            {
                Show = true,
                Position = "right",
                TextBorderColor = ChartNeutrals.Background,
                TextBorderWidth = LabelOutlinePx,
            },
            EdgeSymbol = new[] { "none", undirected ? "none" : "arrow" },
            EdgeSymbolSize = ArrowSizePx,
            Data = nodes,
            Links = links,
            LineStyle = new GraphEdgeLineStyleOption
            {
                Opacity = DirectedEdgeOpacity,
                Curveness = 0.15,
                Color = undirected ? ChartNeutrals.PairLine : "source",
            },
            Emphasis = new GraphSeriesOptionEmphasis
            {
                Focus = "adjacency",
                // A hovered line shows in full, however faint it is.
                LineStyle = new LineStyleOption { Width = 4, Opacity = undirected ? MaxEdgeOpacity : null },
                Label = new SeriesLabelOption { Show = true },
            },
            Blur = undirected ? new GraphSeriesOptionBlur { LineStyle = new LineStyleOption { Opacity = BlurredEdgeOpacity } } : null,
        };
        GraphPlacement.PlaceNodes(series, positions, FrameHeightPx, VerticalPaddingPx);
        return new ChartOptions
        {
            Tooltip = new TooltipOption { ValueFormatter = ChartCallbacks.RegionalValue },
            Series = series,
        };
    }

    private int WeightOf(string userId) => NodeWeights.GetValueOrDefault(userId);

    private static int SymbolSize(int weight, int max)
    {
        if (max <= 0)
            return UnweightedSymbolPx;
        double ratio = Math.Sqrt((double)weight / max);
        return (int)Math.Round(MinSymbolPx + ratio * SymbolGrowthPx, MidpointRounding.ToEven);
    }

    private static double EdgeWidth(int count, int max)
    {
        if (max <= 0)
            return MinEdgeWidthPx;
        return Math.Round(MinEdgeWidthPx + (double)count / max * EdgeWidthGrowthPx, 1, MidpointRounding.ToEven);
    }

    internal static double EdgeOpacity(int count, int max) =>
        max <= 0 ? MinEdgeOpacity : Math.Round(MinEdgeOpacity + (MaxEdgeOpacity - MinEdgeOpacity) * Math.Pow((double)count / max, EdgeOpacityCurve), 2, MidpointRounding.ToEven);

    private string NameOf(string userId) => MemberDisplayName.FromMap(UserNames, userId);

    private string ColorOf(string userId) => UserColorsPalette.MemberColorOrAggregate(UserColors, userId);
}
