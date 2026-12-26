using BlazorECharts.Events;
using BlazorECharts.Options;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

/// <summary>Every chat as a tile sized by its messages; a click on a tile opens the chat's statistics.</summary>
public class ChatTreemapComponent : ComponentBase
{
    // As tall as the pie beside it on the Overview, so the row stays even.
    public const int ChartHeightPx = ChartHeights.Half;

    protected static readonly string ChartHeight = CssPx.Of(ChartHeightPx);

    private const int TileGapPx = 2;

    // The tile-label layout callback measures the label with the same three numbers.
    internal const int LabelFontSize = 13;
    internal const int LabelLineHeight = 18;
    internal const int LabelPaddingPx = 5;

    /// <summary>The rich part of a tile's label that holds its number; the name is the plain text before it.</summary>
    internal const string CountRichKey = "count";

    [Inject] protected NavigationManager Navigation { get; set; } = default!;

    /// <summary>Kept by the caller between renders: new tiles redraw the chart.</summary>
    [Parameter, EditorRequired] public ChatTiles Tiles { get; set; } = ChatTiles.Empty;

    protected ChartOptions Options { get; private set; } = new();

    private ChatTiles? _builtFrom;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_builtFrom, Tiles))
            return;

        _builtFrom = Tiles;
        Options = Build(Tiles);
    }

    protected void OpenClickedChat(ClickEvent click)
    {
        if (Tiles.OfDialog(click.DataId) is { } tile)
            Navigation.NavigateTo(AppRoutes.DialogStatistics(tile.DialogId));
    }

    private static TreemapSeriesNodeItemOption Node(ChatTile tile) => new()
    {
        Id = tile.DialogId,
        Name = tile.Name,
        // The share rides along for the tooltip; the area is the first value.
        Value = [tile.Messages, Math.Round(tile.Share * 100, 2, MidpointRounding.ToEven)],
        ItemStyle = new StaticTreemapSeriesItemStyleOption { Color = tile.Color },
    };

    internal static ChartOptions Build(ChatTiles tiles) => new()
    {
        Tooltip = new TooltipOption { Formatter = ChartCallbacks.ChatTileTooltip },
        Series = new TreemapSeriesOption
        {
            Data = [.. tiles.Tiles.Select(Node)],
            // The chart is one flat level: no zooming into a tile, no way back to show.
            NodeClick = false,
            Roam = false,
            Breadcrumb = new TreemapSeriesOptionBreadcrumb { Show = false },
            Left = 0,
            Right = 0,
            Top = EChartSaving.ButtonHeightPx,
            Bottom = 0,
            ItemStyle = new TreemapSeriesItemStyleOption { BorderColor = ChartNeutrals.Background, BorderWidth = 0, GapWidth = TileGapPx },
            Label = new TreemapSeriesLabelOption
            {
                Show = true,
                Color = ChartNeutrals.Label,
                FontSize = LabelFontSize,
                // No line height of the label's own: the name's line then shrinks away with its font when the layout
                // callback hides the name.
                Padding = LabelPaddingPx,
                // Should the layout callback's measure and the drawing differ by a pixel, a cut name ends in "…", not
                // in ECharts' "...".
                Ellipsis = "…",
                Formatter = ChartCallbacks.ChatTileLabel,
                Rich = new() { [CountRichKey] = new TextCommonOption { FontSize = LabelFontSize, LineHeight = LabelLineHeight } },
            },
            LabelLayout = ChartCallbacks.ChatTileLabelLayout,
        },
    };
}
