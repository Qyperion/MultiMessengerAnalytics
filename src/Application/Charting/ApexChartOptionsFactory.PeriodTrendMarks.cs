using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using System.Text.Json;

namespace MultiMessengerAnalytics.Application.Charting;

public static partial class ApexChartOptionsFactory
{
    /// <summary>Inclusive index ranges.</summary>
    public static IReadOnlyList<(int Start, int End)> LowVolumeRuns(IReadOnlyList<PeriodVolume> periods, int threshold)
    {
        var runs = new List<(int Start, int End)>();
        for (int index = 0; index < periods.Count; index++)
        {
            if (periods[index].Messages >= threshold)
                continue;

            int start = index;
            while (index + 1 < periods.Count && periods[index + 1].Messages < threshold)
                index++;
            runs.Add((start, index));
        }

        return runs;
    }

    /// <summary>Only for a line or area chart: over bars the band would half-cover the neighbours.</summary>
    public static void FadeLowVolumePeriods<TViewModel>(
        ApexChartOptions<TViewModel> options, IReadOnlyList<PeriodVolume> periods, int threshold)
        where TViewModel : class
    {
        var annotations = options.Annotations ??= new Annotations();
        annotations.Xaxis = WithMarks(annotations.Xaxis, LowVolumeMarks, LowVolumeRuns(periods, threshold).Select(run => new AnnotationsXAxis
        {
            X = periods[Math.Max(0, run.Start - 1)].Label,
            X2 = periods[Math.Min(periods.Count - 1, run.End + 1)].Label,
            FillColor = ChartNeutrals.Background,
            Opacity = LowVolumeFadeOpacity,
            BorderColor = "transparent",
        }));
    }

    /// <summary>Owns the tooltip's x formatter: <c>wwwroot/js/partial-periods.js</c> reads the notes off it to pick
    /// which stretches of each line and of its dashed forecast copy show.</summary>
    public static ApexChartOptions<TViewModel> MarkPartialPeriods<TViewModel>(ApexChartOptions<TViewModel> options, PartialPeriodMarks marks)
        where TViewModel : class
    {
        options.Tooltip ??= new Tooltip();
        if (marks.IsEmpty)
        {
            options.ForecastDataPoints = null;
            options.Tooltip.X = null;
            return options;
        }

        options.ForecastDataPoints = new ForecastDataPoints
        {
            Count = 1,
            DashArray = PartialPeriodDashPx,
            FillOpacity = PartialPeriodAreaFillOpacity,
        };
        string notes = JsonSerializer.Serialize(
            new { labels = marks.NotesByLabel, series = marks.NotesBySeries, background = ChartNeutrals.Background, labelColor = AxisTextColor });
        options.Tooltip.X = new TooltipX { Formatter = PartialPeriodLabelJs.Replace(PartialPeriodNotesPlaceholder, notes) };
        if (marks.NotesBySeries.Count > 0)
        {
            options.Tooltip.Y ??= new TooltipY();
            options.Tooltip.Y.Title = new TooltipYTitle { Formatter = PartialPeriodSeriesNameJs };
        }

        return options;
    }

    /// <summary>Puts each period's total after its name in the tooltip's title, as the chart that stacked them leaves the
    /// sum to the eye. Call after <see cref="MarkPartialPeriods"/>: its notes keep riding on the formatter.</summary>
    public static ApexChartOptions<TViewModel> WithPeriodTotalsInTooltip<TViewModel>(
        ApexChartOptions<TViewModel> options, IReadOnlyDictionary<string, string> totalByLabel)
        where TViewModel : class
    {
        WrapTooltipTitle(options, PeriodTotalTitleJs.Replace(PeriodTotalsPlaceholder, JsonSerializer.Serialize(totalByLabel)));
        return options;
    }

    /// <summary>The scripts read their marks off the formatter, so what rides on the one it wraps rides on.</summary>
    /// <param name="titleJs">A function of the title so far and the period's label.</param>
    private static void WrapTooltipTitle<TViewModel>(ApexChartOptions<TViewModel> options, string titleJs, string marksJs = "null")
        where TViewModel : class
    {
        options.Tooltip ??= new Tooltip();
        options.Tooltip.X = new TooltipX
        {
            Formatter = TooltipTitleJs
                .Replace(TitlePlaceholder, titleJs)
                .Replace(MarksPlaceholder, marksJs)
                .Replace(InnerFormatterPlaceholder, options.Tooltip.X?.Formatter ?? "null"),
        };
    }

    private const string PeriodTotalsPlaceholder = "PERIOD_TOTALS";
    private const string InnerFormatterPlaceholder = "INNER_FORMATTER";
    private const string TitlePlaceholder = "TITLE_OF";
    private const string MarksPlaceholder = "OWN_MARKS";

    private const string PeriodTotalTitleJs = """
        (function () {
            var totals = PERIOD_TOTALS;
            return function (title, label) {
                var total = totals[label];
                return total ? title + ' · ' + total : title;
            };
        })()
        """;

    private const string TooltipTitleJs = """
        (function () {
            var inner = INNER_FORMATTER;
            var titleOf = TITLE_OF;
            var format = function (val, opts) {
                var label = apexTooltip.labelOf(val, opts);
                return titleOf(inner ? inner(val, opts) : label, label);
            };
            return Object.assign(format, inner, OWN_MARKS);
        })()
        """;

    private const int PartialPeriodDashPx = 6;
    private const double PartialPeriodAreaFillOpacity = 0.5;

    private const string PartialPeriodNotesPlaceholder = "PARTIAL_PERIOD_NOTES";

    /// <summary>The notes ride on the formatter for the marking hook.</summary>
    private const string PartialPeriodLabelJs = """
        (function () {
            var notes = PARTIAL_PERIOD_NOTES;
            var format = function (val, opts) {
                var label = apexTooltip.labelOf(val, opts);
                var note = notes.labels[label];
                return note ? label + ' · ' + note : label;
            };
            format.partialPeriods = notes;
            return format;
        })()
        """;

    private const string PartialPeriodSeriesNameJs = """
        function (seriesName, opts) {
            var format = opts.w.config.tooltip.x.formatter;
            var notes = format && format.partialPeriods && format.partialPeriods.series[seriesName];
            var note = notes && notes[apexTooltip.labelsOf(opts.w)[opts.dataPointIndex]];
            return apexTooltip.encode(note ? seriesName + ' · ' + note : seriesName) + ': ';
        }
        """;

    public static void MarkIsolatedPoints<TViewModel>(
        ApexChartOptions<TViewModel> options, IEnumerable<decimal?> values, string color)
        where TViewModel : class =>
        MarkIsolatedPoints(options, [(values, color)]);

    public static void MarkIsolatedPoints<TViewModel>(
        ApexChartOptions<TViewModel> options, IReadOnlyList<(IEnumerable<decimal?> Values, string Color)> series)
        where TViewModel : class
    {
        options.Markers ??= new Markers();
        options.Markers.Discrete =
        [
            .. series.SelectMany((line, seriesIndex) => IsolatedPoints.IndexesOf<decimal>([.. line.Values])
                .Select(index => IsolatedPointMarker(seriesIndex, index, line.Color))),
        ];
    }

    /// <summary>A period between two gaps has no width for a stacked area to fill: each band holding a share there gets
    /// a dot on its top instead.</summary>
    public static void MarkIsolatedStackPeriods<TViewModel>(
        ApexChartOptions<TViewModel> options, IReadOnlyList<(IReadOnlyList<decimal?> Values, string Color)> bands)
        where TViewModel : class
    {
        options.Markers ??= new Markers();
        options.Markers.Discrete =
        [
            .. bands.SelectMany((band, seriesIndex) => IsolatedPoints.IndexesOf(band.Values)
                .Where(index => band.Values[index] > 0)
                .Select(index => IsolatedPointMarker(seriesIndex, index, band.Color))),
        ];
    }

    private static MarkersDiscrete IsolatedPointMarker(int seriesIndex, int dataPointIndex, string color) => new()
    {
        SeriesIndex = seriesIndex,
        DataPointIndex = dataPointIndex,
        FillColor = color,
        StrokeColor = ChartNeutrals.Background,
        Size = IsolatedPointMarkerSize,
    };

    public static void AlignWithVolumeStrip<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        options.Yaxis[0].Labels ??= new YAxisLabels();
        options.Yaxis[0].Labels.MinWidth = PeriodPlotAxisLabelWidthPx;
        options.Yaxis[0].Labels.MaxWidth = PeriodPlotAxisLabelWidthPx;
    }

    /// <summary>Charts of one group show the hovered period's cursor and tooltip together, and zoom together.
    /// ApexCharts carries the pointer's pixel over, so every chart of a group gets the same axis label width, and it
    /// pairs only charts drawn alike over the same periods: lines and areas with each other, columns with columns.
    /// Keep the two kinds in groups of their own, or zooming a line chart would cut its neighbour's columns.</summary>
    public static ApexChartOptions<TViewModel> ShareCursor<TViewModel>(ApexChartOptions<TViewModel> options, string group)
        where TViewModel : class
    {
        options.Chart.Group = group;
        AlignWithVolumeStrip(options);
        return options;
    }

    /// <summary>One per component instance: two open chats, or a chat and a pair of it, must not move each other's
    /// cursor.</summary>
    public static string NewCursorGroup() => $"cursor-{Guid.NewGuid()}";

    public static ApexChartOptions<PeriodVolume> CreateVolumeStripOptions()
    {
        var options = CreateChartOptions<PeriodVolume>(
            colors: [SeriesColorsPalette.WholeConversation], yAxisTitle: "Messages");
        options.Chart.Toolbar = new Toolbar { Show = false };
        StartValueAxisAtZero(options);
        options.Yaxis[0].TickAmount = VolumeStripTickAmount;
        AlignWithVolumeStrip(options);
        HidePeriodLabels(options);
        options.Stroke = new Stroke { Curve = Curve.Stepline, Width = 1 };
        options.Fill = new Fill { Type = FillType.Solid, Opacity = VolumeStripFillOpacity };
        options.DataLabels = new DataLabels { Enabled = false };
        options.Legend = new Legend { Show = false };
        return options;
    }

    /// <summary>Size the row with <see cref="PeriodRowHeight"/>.</summary>
    public static ApexChartOptions<TViewModel> CreatePeriodRowOptions<TViewModel>(
        string color, string group, int pointCount, ActivityChartGrouping granularity, bool namesPeriods)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>(colors: [color]);
        options.Chart.Group = group;
        options.Chart.Toolbar = new Toolbar { Show = false };
        options.Chart.ParentHeightOffset = 0;
        options.Yaxis =
        [
            new YAxis
            {
                Min = 0,
                TickAmount = PeriodRowTickAmount,
                Labels = new YAxisLabels
                {
                    Formatter = ApexFormatterJs.ValueAxis,
                    MinWidth = PeriodRowAxisLabelWidthPx,
                    MaxWidth = PeriodRowAxisLabelWidthPx,
                },
            },
        ];
        if (!namesPeriods)
            HidePeriodLabels(options);
        UseSparsePeriodLabels(options, pointCount, granularity);
        options.Grid ??= new Grid();
        options.Grid.Padding ??= new Padding();
        options.Grid.Padding.Top = -PeriodRowTopInsetPx;
        options.Stroke = new Stroke { Curve = Curve.Straight, Width = 2 };
        options.Fill = new Fill { Type = FillType.Solid, Opacity = PeriodRowFillOpacity };
        options.DataLabels = new DataLabels { Enabled = false };
        options.Legend = new Legend { Show = false };
        return options;
    }

    public static int PeriodRowHeight(bool namesPeriods) =>
        namesPeriods ? PeriodRowHeightPx + PeriodLabelsHeightPx : PeriodRowHeightPx;

    /// <summary>Transparent rather than hidden: ApexCharts insets the plot's right edge by half the last label's width,
    /// so only a chart with the same labels ends where the one showing them does.</summary>
    private static void HidePeriodLabels<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        options.Xaxis = new XAxis
        {
            Labels = new XAxisLabels { Style = new AxisLabelStyle { Colors = "transparent" } },
            AxisTicks = new AxisTicks { Show = false },
            Tooltip = new XAxisTooltip { Enabled = false },
        };
        options.Grid = new Grid { Padding = new Padding { Bottom = -PeriodLabelsHeightPx } };
    }

    private const int IsolatedPointMarkerSize = 3;

    private const double LowVolumeFadeOpacity = 0.72;
    /// <summary>Fits "1 694 109", the widest label a count axis shows.</summary>
    private const int PeriodPlotAxisLabelWidthPx = 56;
    private const int VolumeStripTickAmount = 2;
    private const double VolumeStripFillOpacity = 0.35;

    private const int PeriodLabelsHeightPx = 18;

    private const int PeriodRowHeightPx = 110;

    /// <summary>ApexCharts reserves a band over the plot for a toolbar and a title a row has neither of.</summary>
    private const int PeriodRowTopInsetPx = 12;

    private const int PeriodRowAxisLabelWidthPx = 44;
    private const int PeriodRowTickAmount = 2;
    private const double PeriodRowFillOpacity = 0.15;
}
