using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Components.Charts;

public class TreemapChartComponent : ComponentBase
{
    /// <summary>Kept by the caller between renders: a new list redraws the chart.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<TreemapTile> Tiles { get; set; } = [];

    protected ApexChartOptions<TreemapTile> Options { get; } = ApexChartOptionsFactory.CreateTreemapOptions<TreemapTile>(TreemapPalette.Tile);

    protected bool Draws => Tiles.Count >= TreemapTile.MinTilesToDraw;

    // A null leaves the tile to the shades of the chart color.
    protected static string? TileColor(TreemapTile tile) => tile.IsRest ? TreemapPalette.Rest : null;
}
