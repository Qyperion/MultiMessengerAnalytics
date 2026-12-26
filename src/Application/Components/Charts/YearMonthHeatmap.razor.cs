using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Three grids share one chart: the year × month cells, each month's total over every year above them and
/// each year's total to their right. A cell takes its color from the model, so the chart draws no color scale.</summary>
public class YearMonthHeatmapComponent : ComponentBase
{
    private static readonly EdgeTotalsLayout Layout = new(
        CellsLeftPx: 60,
        CellsRightPx: 250,
        CellsTopPx: 112,
        CellsBottomPx: 36,
        ColumnBarsTopPx: 24,
        ColumnBarsHeightPx: 80,
        RowBarsRightPx: 70,
        RowBarsWidthPx: 160);

    private const int RowPitchPx = 40;

    private const string MonthBarCategoryGap = "8%";
    private const string YearBarCategoryGap = "18%";

    /// <summary>Kept by the caller between renders: a new one redraws the chart.</summary>
    [Parameter, EditorRequired] public YearMonthActivity Activity { get; set; } = YearMonthActivity.Empty;

    protected ChartOptions? Options { get; private set; }

    protected string ChartHeight { get; private set; } = string.Empty;

    private readonly ReferenceCached<YearMonthActivity, ChartOptions?> _options = new();

    protected override void OnParametersSet()
    {
        Options = _options.Get(Activity, activity => activity.HasMonths ? Build(activity) : null);
        ChartHeight = CssPx.Of(HeightPx(Activity.Years.Count));
    }

    public static int HeightPx(int years) => Layout.CellsTopPx + years * RowPitchPx + Layout.CellsBottomPx;

    public static ChartOptions Build(YearMonthActivity activity)
    {
        string[] years = [.. activity.Years.Select(YearLabel)];
        return new ChartOptions
        {
            Tooltip = new TooltipOption { Trigger = "item", Formatter = ChartCallbacks.TitledLines },
            Grid = EdgeTotalsHeatmap.Grids(Layout),
            XAxis = EdgeTotalsHeatmap.XAxes(CalendarNames.ShortMonths),
            YAxis = EdgeTotalsHeatmap.YAxes(years, firstRowOnTop: false),
            Series = [Cells(activity), MonthTotals(activity), YearTotals(activity)],
        };
    }

    private static HeatmapSeriesOption Cells(YearMonthActivity activity) => new()
    {
        XAxisIndex = EdgeTotalsHeatmap.CellsGrid,
        YAxisIndex = EdgeTotalsHeatmap.CellsGrid,
        Data =
        [
            .. activity.Years.SelectMany(year => year.Months.Select((count, month) => (count, month))
                .Where(cell => cell.count.HasValue)
                .Select(cell => (HeatmapSeriesOptionDataItem?)new HeatmapDataItemOption
                {
                    Value = [CalendarNames.ShortMonths[cell.month], YearLabel(year), cell.count ?? 0],
                    AdditionalProperties = { [ChartCallbacks.TooltipLinesField] = Lines($"{CalendarNames.ShortMonths[cell.month]} {YearLabel(year)}", cell.count ?? 0) },
                    ItemStyle = new HeatmapDataItemStyleOption { Color = activity.CellColor(year, cell.count ?? 0) },
                })),
        ],
        Label = new SeriesLabelOption
        {
            Show = true,
            FontSize = 12,
            FontWeight = "bold",
            Color = HeatmapPalette.CellLabel,
            Formatter = ChartCallbacks.CellCount,
        },
        ItemStyle = EdgeTotalsHeatmap.CellFrame,
        Emphasis = EdgeTotalsHeatmap.HoveredCellFrame,
    };

    private static BarSeriesOption MonthTotals(YearMonthActivity activity) => new()
    {
        XAxisIndex = EdgeTotalsHeatmap.ColumnBarsGrid,
        YAxisIndex = EdgeTotalsHeatmap.ColumnBarsGrid,
        BarCategoryGap = MonthBarCategoryGap,
        ItemStyle = new BarItemStyleOption { Color = UserColorsPalette.AggregateColumns },
        Label = TotalLabel("top", fontSize: 11),
        Data =
        [
            .. activity.MonthTotals.Select((total, month) => (BarSeriesOptionDataItem?)new BarDataItemOption
            {
                Value = total,
                AdditionalProperties = { [ChartCallbacks.TooltipLinesField] = Lines($"{CalendarNames.Months[month]}, every year shown", total) },
            }),
        ],
    };

    private static BarSeriesOption YearTotals(YearMonthActivity activity) => new()
    {
        XAxisIndex = EdgeTotalsHeatmap.RowBarsGrid,
        YAxisIndex = EdgeTotalsHeatmap.RowBarsGrid,
        BarCategoryGap = YearBarCategoryGap,
        Label = TotalLabel("right", fontSize: 12),
        Data =
        [
            .. activity.Years.Select(year => (BarSeriesOptionDataItem?)new BarDataItemOption
            {
                Value = year.Total,
                AdditionalProperties = { [ChartCallbacks.TooltipLinesField] = Lines(year.PartialNote is { } note ? $"{YearLabel(year)} ({note})" : YearLabel(year), year.Total) },
                ItemStyle = year.PartialNote is null ? new StaticBarItemStyleOption { Color = year.Color } : BarHatch.Of(year.Color),
            }),
        ],
    };

    private static BarLabelOption TotalLabel(string position, int fontSize) => new()
    {
        Show = true,
        Position = position,
        FontSize = fontSize,
        Color = ChartNeutrals.AxisLabel,
        Formatter = ChartCallbacks.BarTotal,
    };

    private static EChartsValue Lines(string title, int messages) => EChartsValue.From<string[]>([title, NumberFormat.Quantity(messages, "message")]);

    private static string YearLabel(YearMonthRow year) => year.Year.ToString(CultureInfo.InvariantCulture);
}
