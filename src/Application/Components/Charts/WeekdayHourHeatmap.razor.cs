using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Three grids share one chart: the weekday × hour cells, the hour totals above them and the weekday totals
/// to their right, both stacked by member.</summary>
public class WeekdayHourHeatmapComponent : ComponentBase
{
    public const int ChartHeightPx = 520;

    protected static readonly string ChartHeight = CssPx.Of(ChartHeightPx);

    private static readonly EdgeTotalsLayout Layout = new(
        CellsLeftPx: 60,
        CellsRightPx: 250,
        CellsTopPx: 130,
        CellsBottomPx: 96,
        ColumnBarsTopPx: 34,
        ColumnBarsHeightPx: 86,
        RowBarsRightPx: 70,
        RowBarsWidthPx: 160);

    private const int CellsGrid = EdgeTotalsHeatmap.CellsGrid;
    private const int HourBarsGrid = EdgeTotalsHeatmap.ColumnBarsGrid;
    private const int WeekdayBarsGrid = EdgeTotalsHeatmap.RowBarsGrid;

    private const string HourStack = "hours";
    private const string WeekdayStack = "weekdays";

    // Set on a grid's last bar series, these lay the transparent totals bar over the stack it sums.
    private const string OverlaidBarGap = "-100%";
    private const string HourBarCategoryGap = "12%";
    private const string WeekdayBarCategoryGap = "18%";

    private const string TransparentFill = "transparent";

    private static readonly string[] Hours = [.. Enumerable.Range(0, HourWeekdayGrid.HourBins).Select(ClockFormat.HourOfDay)];
    private static readonly string[] Weekdays = [.. WeekdayLabel.MondayFirst.Select(WeekdayLabel.Short)];

    [Parameter, EditorRequired] public WeekdayHourActivity Activity { get; set; } = default!;
    [Parameter, EditorRequired] public string EmptyText { get; set; } = default!;

    protected ChartOptions? Options { get; private set; }

    private readonly ReferenceCached<WeekdayHourActivity, ChartOptions?> _options = new();

    // The tab passes a new model only for new statistics, so an unrelated re-render issues no new setOption.
    protected override void OnParametersSet() => Options = _options.Get(Activity, activity => activity.HasMessages ? Build(activity) : null);

    private static ChartOptions Build(WeekdayHourActivity activity) => new()
    {
        Tooltip = new TooltipOption { Trigger = "item", Formatter = ChartCallbacks.WeekdayHourTooltip },
        Legend = new ScrollableLegendOption
        {
            Data = [.. activity.Stacks.Select(stack => (LegendDataItem?)stack.Name)],
            Top = 0,
            Right = EChartSaving.ButtonWidthPx,
            SelectedMode = false,
        },
        Grid = EdgeTotalsHeatmap.Grids(Layout),
        XAxis = EdgeTotalsHeatmap.XAxes(Hours),
        YAxis = EdgeTotalsHeatmap.YAxes(Weekdays, firstRowOnTop: true),
        VisualMap = new ContinuousVisualMapOption
        {
            Min = 0,
            Max = activity.BusiestCell,
            SeriesIndex = 0,
            Orient = "horizontal",
            Left = Layout.CellsLeftPx,
            Bottom = 4,
            ItemWidth = 14,
            ItemHeight = 220,
            Calculable = true,
            Text = ["more", "fewer"],
            InRange = new VisualMapChannelsOption { Color = HeatmapPalette.Scale.ToArray() },
        },
        Series = Series(activity),
    };

    private static SeriesOption[] Series(WeekdayHourActivity activity) =>
    [
        Cells(activity),
        .. activity.Stacks.Select(stack => StackBar(stack, stack.ByHour, HourStack, HourBarsGrid)),
        TotalsBar(activity.HourTotals, HourBarsGrid, HourBarCategoryGap, labelPosition: "top", labelFontSize: 10),
        .. activity.Stacks.Select(stack => StackBar(stack, stack.ByWeekday, WeekdayStack, WeekdayBarsGrid)),
        TotalsBar(activity.WeekdayTotals, WeekdayBarsGrid, WeekdayBarCategoryGap, labelPosition: "right", labelFontSize: 12),
    ];

    // A cell names its hour and weekday, so the tooltip reads them without a lookup.
    private static HeatmapSeriesOption Cells(WeekdayHourActivity activity) => new()
    {
        XAxisIndex = CellsGrid,
        YAxisIndex = CellsGrid,
        Data =
        [
            .. activity.Cells.SelectMany((hours, weekday) => hours.Select((count, hour) =>
                (HeatmapSeriesOptionDataItem?)new OptionDataValue?[] { Hours[hour], Weekdays[weekday], count })),
        ],
        Label = new SeriesLabelOption { Show = true, FontSize = 11, Formatter = ChartCallbacks.HeatCellCount },
        ItemStyle = EdgeTotalsHeatmap.CellFrame,
        Emphasis = EdgeTotalsHeatmap.HoveredCellFrame,
    };

    private static BarSeriesOption StackBar(WeekdayHourStack stack, IReadOnlyList<int> counts, string stackName, int grid) => new()
    {
        Name = stack.Name,
        Stack = stackName,
        XAxisIndex = grid,
        YAxisIndex = grid,
        ItemStyle = new BarItemStyleOption { Color = stack.Color },
        Data = [.. counts.Select(count => (BarSeriesOptionDataItem?)count)],
    };

    private static BarSeriesOption TotalsBar(
        IReadOnlyList<int> totals, int grid, string categoryGap, string labelPosition, int labelFontSize) => new()
        {
            XAxisIndex = grid,
            YAxisIndex = grid,
            Silent = true,
            BarGap = OverlaidBarGap,
            BarCategoryGap = categoryGap,
            ItemStyle = new BarItemStyleOption { Color = TransparentFill },
            Label = new BarLabelOption
            {
                Show = true,
                Position = labelPosition,
                FontSize = labelFontSize,
                Color = ChartNeutrals.AxisLabel,
                Formatter = ChartCallbacks.BarTotal,
            },
            Data = [.. totals.Select(total => (BarSeriesOptionDataItem?)total)],
        };
}
