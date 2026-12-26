using BlazorECharts.Options;
using BlazorECharts.Values;

using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>Where the three grids of a heatmap with totals along its edges sit in the chart: the cells, the bars of
/// the column totals above them and the bars of the row totals to their right.</summary>
public sealed record EdgeTotalsLayout(
    int CellsLeftPx,
    int CellsRightPx,
    int CellsTopPx,
    int CellsBottomPx,
    int ColumnBarsTopPx,
    int ColumnBarsHeightPx,
    int RowBarsRightPx,
    int RowBarsWidthPx);

/// <summary>The frame shared by the heatmaps that sum their cells along both edges. The cells, the column bars and
/// the row bars take the grid, and the axes, of the same index.</summary>
public static class EdgeTotalsHeatmap
{
    public const int CellsGrid = 0;
    public const int ColumnBarsGrid = 1;
    public const int RowBarsGrid = 2;

    public static GridOption[] Grids(EdgeTotalsLayout layout) =>
    [
        new GridOption { Left = layout.CellsLeftPx, Right = layout.CellsRightPx, Top = layout.CellsTopPx, Bottom = layout.CellsBottomPx },
        new GridOption { Left = layout.CellsLeftPx, Right = layout.CellsRightPx, Top = layout.ColumnBarsTopPx, Height = layout.ColumnBarsHeightPx },
        new GridOption { Right = layout.RowBarsRightPx, Width = layout.RowBarsWidthPx, Top = layout.CellsTopPx, Bottom = layout.CellsBottomPx },
    ];

    public static XAxisOption?[] XAxes(IReadOnlyList<string> columns) =>
    [
        new XAxisCategoryOption
        {
            GridIndex = CellsGrid,
            Data = Categories(columns),
            AxisTick = new CategoryAxisTickOption { Show = false },
            AxisLine = EChartAxisStyle.Line(),
            AxisLabel = new CategoryAxisLabelOption { Color = ChartNeutrals.AxisLabel },
        },
        new XAxisCategoryOption { GridIndex = ColumnBarsGrid, Data = Categories(columns), Show = false },
        new XAxisValueOption { GridIndex = RowBarsGrid, Show = false },
    ];

    /// <param name="firstRowOnTop">False stacks the rows upwards, the first at the bottom.</param>
    public static YAxisOption?[] YAxes(IReadOnlyList<string> rows, bool firstRowOnTop) =>
    [
        new YAxisCategoryOption
        {
            GridIndex = CellsGrid,
            Data = Categories(rows),
            Inverse = firstRowOnTop,
            AxisTick = new CategoryAxisTickOption { Show = false },
            AxisLine = EChartAxisStyle.Line(),
            AxisLabel = new CategoryAxisLabelOption { Color = ChartNeutrals.AxisLabel },
        },
        new YAxisValueOption { GridIndex = ColumnBarsGrid, Show = false },
        new YAxisCategoryOption { GridIndex = RowBarsGrid, Data = Categories(rows), Inverse = firstRowOnTop, Show = false },
    ];

    public static HeatmapSeriesItemStyleOption CellFrame => new() { BorderColor = ChartNeutrals.Background, BorderWidth = 2 };

    public static HeatmapSeriesOptionEmphasis HoveredCellFrame => new()
    {
        ItemStyle = new HeatmapSeriesItemStyleOption { BorderColor = HeatmapPalette.HoveredCellBorder },
    };

    private static CategoryAxisDataItemOption?[] Categories(IReadOnlyList<string> names) =>
        [.. names.Select(name => (CategoryAxisDataItemOption?)name)];
}
