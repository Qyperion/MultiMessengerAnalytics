using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;

using System.Text.Json;

namespace MultiMessengerAnalytics.Application.Charting;

public static partial class ApexChartOptionsFactory
{
    /// <summary>A heatmap of a row per series and a cell per period, colored by the range its count falls in and
    /// left blank where the count is zero; the ranges are the legend. Unlike the other heatmaps it writes no number
    /// into a cell — the cells are a few pixels wide — and uses one hue for every row. Size the chart with
    /// <see cref="ActivityStripsHeight"/>.</summary>
    public static ApexChartOptions<TViewModel> CreateActivityStripsOptions<TViewModel>(ActivityStrips strips)
        where TViewModel : class
    {
        // A count outside every range — zero — takes the series color.
        var options = CreateChartOptions<TViewModel>([ChartNeutrals.Background]);
        options.Chart.Toolbar = new Toolbar { Show = false };
        options.Chart.Zoom = new Zoom { Enabled = false };
        options.Chart.Animations = new Animations { Enabled = false };
        options.DataLabels = new DataLabels { Enabled = false };
        options.Stroke = new Stroke { Width = ActivityStripCellGapPx, Colors = [ChartNeutrals.Background] };
        options.Legend = new Legend
        {
            Position = LegendPosition.Bottom,
            OnItemClick = new LegendOnItemClick { ToggleDataSeries = false },
        };
        options.PlotOptions = new PlotOptions
        {
            Heatmap = new PlotOptionsHeatmap
            {
                EnableShades = false,
                Radius = 0,
                ColorScale = new PlotOptionsHeatmapColorScale
                {
                    Ranges =
                    [
                        .. strips.Ranges.Select(range => new PlotOptionsHeatmapColorScaleRange
                        {
                            From = range.From,
                            To = range.To,
                            Color = range.Color,
                            Name = range.Label,
                        }),
                    ],
                },
            },
        };

        var yearByPeriod = strips.Periods
            .Zip(strips.AxisLabels)
            .Where(period => period.Second.Length > 0)
            .ToDictionary(period => period.First, period => period.Second);
        options.Xaxis = new XAxis
        {
            Labels = new XAxisLabels
            {
                Rotate = 0,
                HideOverlappingLabels = false,
                Formatter = ActivityStripYearLabelJs.Replace(ActivityStripYearsPlaceholder, JsonSerializer.Serialize(yearByPeriod)),
            },
            AxisTicks = new AxisTicks { Show = false },
            Tooltip = new XAxisTooltip { Enabled = false },
        };
        options.Yaxis = [new YAxis { Labels = new YAxisLabels { MaxWidth = TimelineRowNameWidthPx, Formatter = ApexFormatterJs.CutName(TimelineRowNameMaxChars) } }];
        options.Tooltip.Custom = ActivityStripTooltipJs;
        return options;
    }

    public static int ActivityStripsHeight(int rowCount) => rowCount * TimelineRowPitchPx + ActivityStripsAxisAndLegendHeightPx;

    private const int ActivityStripsAxisAndLegendHeightPx = 95;
    private const int ActivityStripCellGapPx = 1;

    private const string ActivityStripYearsPlaceholder = "STRIP_YEARS";

    private const string ActivityStripYearLabelJs = """
        function (val) {
            var years = STRIP_YEARS;
            return years[val] || '';
        }
        """;

    // The row's name and the period come from the point: the axes cut the one and name only the years of the other.
    private const string ActivityStripTooltipJs = """
        function (opts) {
            var series = opts.w.config.series[opts.seriesIndex];
            var point = series && series.data && series.data[opts.dataPointIndex];
            if (!point) return '';
            var count = Number(point.y) || 0;
            var messages = count === 0 ? 'no messages' : regionalFormat.number(count, 0) + (count === 1 ? ' message' : ' messages');
            return apexTooltip.card(apexTooltip.encode(series.name), [apexTooltip.encode(point.x) + ': <b>' + messages + '</b>']);
        }
        """;
}
