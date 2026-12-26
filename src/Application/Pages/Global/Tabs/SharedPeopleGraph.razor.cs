using BlazorECharts.Events;
using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

using System.Text;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

/// <summary>The people of several groups and their groups as one graph; a click on a node opens its chat.</summary>
public class SharedPeopleGraphComponent : ComponentBase
{
    public const int ChartHeightPx = 640;

    protected static readonly string ChartHeight = CssPx.Of(ChartHeightPx);

    internal const int VerticalPaddingPx = 40;
    internal const int FrameHeightPx = ChartHeightPx - 2 * VerticalPaddingPx;
    private const int LeftPaddingPx = 24;

    // A label stands to the right of its node, so the rightmost nodes keep room for a long group name.
    private const int RightPaddingPx = 220;

    // The padded canvas's width to height in a full-width card at 1920 px.
    private const double FrameAspect = 2.25;

    private const int LabeledPeople = 12;

    private const int MinGroupSymbolPx = 12;
    private const int GroupSymbolGrowthPx = 26;
    private const int MinPersonSymbolPx = 8;
    private const int PersonSymbolGrowthPx = 14;

    private const double LinkOpacity = 0.25;

    // A label is 12 px, 5 px from its node, in ECharts' Microsoft YaHei on Windows. The widths are a little over the ones
    // measured in it, so a guess errs toward room.
    private const double LabelDistancePx = 5;
    private const double LabelHeightPx = 16;
    private const double CapitalPx = 8.5;
    private const double LetterPx = 7;
    private const double SpacePx = 3.5;
    private const double EmojiPx = 14;

    private const double NodeGapPx = 4;

    private const int PeopleCategory = 0;
    private const int GroupsCategory = 1;

    [Inject] protected NavigationManager Navigation { get; set; } = default!;

    /// <summary>Kept by the caller between renders: a new view redraws the chart.</summary>
    [Parameter, EditorRequired] public SharedGroupPeopleView View { get; set; } = default!;

    protected ChartOptions Options { get; private set; } = new();

    private SharedGroupPeopleView? _builtFrom;
    private Dictionary<string, SharedGraphNode> _nodesById = new(StringComparer.Ordinal);

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_builtFrom, View))
            return;

        _builtFrom = View;
        _nodesById = View.GraphNodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        Options = Build(View.GraphNodes, View.GraphLinks);
    }

    protected void OpenClickedChat(ClickEvent click)
    {
        if (click.DataId is { } id && _nodesById.GetValueOrDefault(id)?.DialogId is { } dialogId)
            Navigation.NavigateTo(AppRoutes.DialogStatistics(dialogId));
    }

    internal static ChartOptions Build(IReadOnlyList<SharedGraphNode> nodes, IReadOnlyList<SharedGraphLink> links)
    {
        var indexOf = nodes.Select((node, index) => (node.Id, index)).ToDictionary(node => node.Id, node => node.index, StringComparer.Ordinal);
        var labeled = Labeled(nodes);
        var symbolSizes = SymbolSizes(nodes);
        var positions = ForceDirectedLayout.Separate(
            ForceDirectedLayout.Arrange(
                nodes.Count,
                [.. links.Select(link => new GraphLink(indexOf[link.PersonNodeId], indexOf[link.GroupNodeId], 1))],
                FrameAspect),
            [.. nodes.Select((node, index) => BoxOf(node, symbolSizes[index], labeled.Contains(node.Id)))],
            FrameAspect,
            FrameHeightPx,
            NodeGapPx);

        var series = new GraphSeriesOption
        {
            Layout = "none",
            Roam = true,
            Categories =
            [
                new GraphCategoryItemOption
                {
                    Name = "People",
                    Symbol = "circle",
                    ItemStyle = new StaticItemStyleOption { Color = UserColorsPalette.Secondary },
                },
                new GraphCategoryItemOption
                {
                    Name = "Groups",
                    Symbol = "roundRect",
                    ItemStyle = new StaticItemStyleOption { Color = UserColorsPalette.Primary },
                },
            ],
            Label = new SeriesLabelOption { Position = "right" },
            // ECharts keeps the label of the bigger node, so a group's name wins over a person's.
            LabelLayout = new LabelLayoutOption { HideOverlap = true },
            Data = BuildNodes(nodes, positions, symbolSizes, labeled),
            Links = BuildLinks(nodes, links),
            LineStyle = new GraphEdgeLineStyleOption { Color = ChartNeutrals.PairLine, Opacity = LinkOpacity, Width = 1 },
            Emphasis = new GraphSeriesOptionEmphasis
            {
                Focus = "adjacency",
                LineStyle = new LineStyleOption { Width = 2, Opacity = 1 },
                Label = new SeriesLabelOption { Show = true },
            },
        };
        GraphPlacement.PlaceNodes(series, positions, FrameHeightPx, VerticalPaddingPx, LeftPaddingPx, RightPaddingPx);
        return new ChartOptions
        {
            Legend = new LegendOption { Top = 0 },
            Tooltip = new TooltipOption(),
            Series = series,
        };
    }

    private static GraphSeriesOptionDataItem?[] BuildNodes(
        IReadOnlyList<SharedGraphNode> nodes, IReadOnlyList<GraphPoint> positions, IReadOnlyList<int> symbolSizes,
        HashSet<string> labeled) =>
    [
        .. nodes.Select((node, index) => (GraphSeriesOptionDataItem?)new GraphNodeItemOption
        {
            Id = node.Id,
            Name = node.Name,
            Category = node.IsGroup ? GroupsCategory : PeopleCategory,
            Value = node.LinksCount,
            X = GraphPlacement.Coordinate(positions[index].X),
            Y = GraphPlacement.Coordinate(positions[index].Y),
            SymbolSize = symbolSizes[index],
            Label = new SeriesLabelOption { Show = labeled.Contains(node.Id) },
            Tooltip = new TooltipOption { Formatter = NodeTooltip(node) },
        }),
    ];

    private static int[] SymbolSizes(IReadOnlyList<SharedGraphNode> nodes)
    {
        int maxGroupLinks = nodes.Where(node => node.IsGroup).Select(node => node.LinksCount).DefaultIfEmpty(1).Max();
        int maxPersonLinks = nodes.Where(node => !node.IsGroup).Select(node => node.LinksCount).DefaultIfEmpty(1).Max();
        return
        [
            .. nodes.Select(node => node.IsGroup
                ? SymbolSize(node.LinksCount, maxGroupLinks, MinGroupSymbolPx, GroupSymbolGrowthPx)
                : SymbolSize(node.LinksCount, maxPersonLinks, MinPersonSymbolPx, PersonSymbolGrowthPx)),
        ];
    }

    // The label stands to the right of its node.
    private static NodeBox BoxOf(SharedGraphNode node, int symbolSizePx, bool isLabeled)
    {
        var symbol = NodeBox.Symbol(symbolSizePx);
        if (!isLabeled)
            return symbol;

        double halfHeight = Math.Max(symbol.Top, LabelHeightPx / 2);
        return new NodeBox(symbol.Left, symbol.Right + LabelDistancePx + LabelWidthPx(node.Name), halfHeight, halfHeight);
    }

    internal static double LabelWidthPx(string text) => text.EnumerateRunes().Sum(rune => rune switch
    {
        { IsBmp: false } => EmojiPx,
        _ when Rune.IsWhiteSpace(rune) => SpacePx,
        _ when Rune.IsUpper(rune) => CapitalPx,
        _ => LetterPx,
    });

    private static GraphEdgeItemOption?[] BuildLinks(IReadOnlyList<SharedGraphNode> nodes, IReadOnlyList<SharedGraphLink> links)
    {
        var namesById = nodes.ToDictionary(node => node.Id, node => node.Name, StringComparer.Ordinal);
        return
        [
            .. links.Select(link => new GraphEdgeItemOption
            {
                Source = link.PersonNodeId,
                Target = link.GroupNodeId,
                Tooltip = new TooltipOption
                {
                    Formatter = $"{EChartTooltipText.Of(namesById[link.PersonNodeId])} wrote in " +
                        EChartTooltipText.Of(namesById[link.GroupNodeId]),
                },
            }),
        ];
    }

    private static HashSet<string> Labeled(IReadOnlyList<SharedGraphNode> nodes) =>
    [
        .. nodes.Where(node => node.IsGroup).Select(node => node.Id),
        .. nodes.Where(node => !node.IsGroup).OrderByDescending(node => node.LinksCount).Take(LabeledPeople).Select(node => node.Id),
    ];

    private static string NodeTooltip(SharedGraphNode node) =>
        $"<b>{EChartTooltipText.Of(node.Name)}</b><br/>" + EChartTooltipText.Of(node.IsGroup
            ? $"{NumberFormat.Quantity(node.LinksCount, "person", "people")} of these wrote here"
            : $"wrote in {NumberFormat.Quantity(node.LinksCount, "group")}");

    private static int SymbolSize(int links, int max, int min, int growth) =>
        (int)Math.Round(min + Math.Sqrt((double)links / Math.Max(max, 1)) * growth, MidpointRounding.ToEven);
}
