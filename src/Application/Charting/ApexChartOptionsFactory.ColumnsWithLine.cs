using ApexCharts;

using MultiMessengerAnalytics.Application.Styling;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Charting;

public static partial class ApexChartOptionsFactory
{
    /// <summary>Columns on the left axis with a line on a right axis of its own, over one set of categories. The
    /// chart's first series must be the columns and its second the line.</summary>
    /// <param name="columnTooltipJs">A JS expression over <c>val</c> for a column's tooltip value, a plain number by
    /// default; the same for <paramref name="lineTooltipJs"/> and <paramref name="lineAxisJs"/>.</param>
    public static ApexChartOptions<TViewModel> CreateColumnsWithLineOptions<TViewModel>(
        string columnColor,
        string lineColor,
        string columnAxisTitle,
        string lineAxisTitle,
        string? columnTooltipJs = null,
        string? lineTooltipJs = null,
        string? lineAxisJs = null,
        string? xAxisTitle = null)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>([columnColor, lineColor], yAxisTitle: columnAxisTitle, xAxisTitle: xAxisTitle);
        options.Yaxis.Add(new YAxis
        {
            Opposite = true,
            Title = new AxisTitle { Text = lineAxisTitle },
            Labels = new YAxisLabels { Formatter = lineAxisJs is null ? ApexFormatterJs.ValueAxis : ApexFormatterJs.Number(lineAxisJs) },
        });
        DrawColumnsUnderLines(options, lineCount: 1, MixedLineWidthPx, MixedLineMarkerSizePx);
        options.Tooltip.Y = new TooltipY
        {
            Formatter = ApexFormatterJs.BySeries(
                columnTooltipJs ?? ApexFormatterJs.TooltipValue, lineTooltipJs ?? ApexFormatterJs.TooltipValue),
        };
        return options;
    }

    /// <summary>For a period chart whose first series is a total and the rest its parts: the total becomes pale columns
    /// on a right axis of its own, and the parts' lines share the left one, so the total no longer flattens them.
    /// Both axes start at zero and take the same number of round steps — left alone, ApexCharts stretches the left
    /// axis of a two-axis chart to the right one's ticks.</summary>
    /// <param name="joinColumns">For a running total, whose columns only grow: drawn without gaps they read as one
    /// staircase instead of a fence.</param>
    public static ApexChartOptions<TViewModel> UseTotalColumnsUnderLines<TViewModel>(
        ApexChartOptions<TViewModel> options,
        string totalName,
        IReadOnlyList<string> lineNames,
        string linesAxisTitle,
        string totalAxisTitle,
        double highestLineValue,
        double highestTotal,
        bool joinColumns = false)
        where TViewModel : class
    {
        var (lines, total) = ValueAxisMath.RoundCountAxes(highestLineValue, highestTotal);
        options.Yaxis =
        [
            CountAxis(linesAxisTitle, [.. lineNames], lines, opposite: false),
            CountAxis(totalAxisTitle, [totalName], total, opposite: true),
        ];
        DrawColumnsUnderLines(options, lineNames.Count, TotalColumnsLineWidthPx, lineMarkerSizePx: 0);
        options.Markers.Shape = new List<MarkerShape> { MarkerShape.Square, MarkerShape.Circle };
        // ApexCharts would otherwise stack the legend in a column per axis.
        options.Legend ??= new Legend();
        options.Legend.ClusterGroupedSeries = false;
        // The toolbar would otherwise cover the right axis' top label.
        if (options.Chart.Toolbar is { Show: true } toolbar)
            toolbar.OffsetY = -TotalColumnsToolbarLiftPx;
        if (joinColumns)
        {
            options.PlotOptions ??= new PlotOptions();
            options.PlotOptions.Bar = new PlotOptionsBar { ColumnWidth = JoinedColumnWidth };
            options.Fill = new Fill { Opacity = 1 };
        }

        return options;
    }

    /// <summary>The axis of the columns set by <see cref="UseTotalColumnsUnderLines{TViewModel}"/>.</summary>
    public const int TotalColumnsAxisIndex = 1;

    private static YAxis CountAxis(string title, List<string> seriesNames, RoundValueAxis scale, bool opposite) => new()
    {
        SeriesName = seriesNames,
        Opposite = opposite,
        Title = new AxisTitle { Text = title },
        Min = 0,
        Max = scale.Max,
        TickAmount = scale.TickAmount,
        ForceNiceScale = false,
        // The least width alone keeps the plots of a cursor group equally wide: with the greatest set on both axes
        // too, ApexCharts lays a two-axis chart out as if the left axis took no room and cuts its labels.
        Labels = new YAxisLabels { Formatter = ApexFormatterJs.ValueAxis, MinWidth = PeriodPlotAxisLabelWidthPx },
    };

    /// <summary>The chart's first series is its columns, the next <paramref name="lineCount"/> are lines over them;
    /// one tooltip lists them all for the hovered category.</summary>
    private static void DrawColumnsUnderLines<TViewModel>(
        ApexChartOptions<TViewModel> options, int lineCount, double lineWidthPx, double lineMarkerSizePx)
        where TViewModel : class
    {
        options.Stroke = new Stroke { Curve = Curve.Straight, Width = [0, .. Enumerable.Repeat(lineWidthPx, lineCount)] };
        options.Markers = new Markers { Size = [0, .. Enumerable.Repeat(lineMarkerSizePx, lineCount)] };
        options.DataLabels = new DataLabels { Enabled = false };
        options.Tooltip ??= new Tooltip();
        options.Tooltip.Shared = true;
        options.Tooltip.Intersect = false;
    }

    /// <summary>For <see cref="CreateColumnsWithLineOptions{TViewModel}"/> whose line is a share of 100 %.</summary>
    public const string PercentLineAxisJs = "regionalFormat.number(val, 0) + '%'";

    public const string PercentLineTooltipJs = ApexFormatterJs.TwoDecimalPercent;

    /// <summary>A column's tooltip value followed by its share of <paramref name="total"/>.</summary>
    public static string ValueWithShareTooltipJs(double total) =>
        $"{ApexFormatterJs.TooltipValue} + ' · ' + regionalFormat.numberFloored(val / {total.ToString("R", CultureInfo.InvariantCulture)} * 100, 2) + '%'";

    /// <summary>Names under a slant, cut to the room below the plot; past <see cref="MaxSlantedLabels"/> columns
    /// every n-th is named and the rest are read from the tooltip, whose title keeps the whole name.</summary>
    public static void UseSlantedCategoryLabels<TViewModel>(ApexChartOptions<TViewModel> options, int categoryCount)
        where TViewModel : class
    {
        options.Xaxis ??= new XAxis();
        options.Xaxis.Labels = new XAxisLabels
        {
            Rotate = SlantedLabelAngle,
            RotateAlways = true,
            Formatter = ApexFormatterJs.CutName(SlantedLabelMaxChars),
            // Without the least height ApexCharts keeps about half of this and cuts every name to a few characters.
            MinHeight = SlantedLabelsHeightPx,
            MaxHeight = SlantedLabelsHeightPx,
            HideOverlappingLabels = true,
        };
        options.Tooltip ??= new Tooltip();
        options.Tooltip.X = new TooltipX { Formatter = ApexFormatterJs.FullCategoryName };
        options.Xaxis.TickAmount = PeriodTickAmount(categoryCount, PeriodLabelStep(categoryCount, granularity: null, MaxSlantedLabels));
    }

    /// <summary>A dashed level across the plot on the line's axis, named at its right end, and a dot where the line
    /// reaches it.</summary>
    public static void MarkLineLevel<TViewModel>(
        ApexChartOptions<TViewModel> options, double level, string label, string reachedAtCategory, double reachedAtValue)
        where TViewModel : class
    {
        var annotations = options.Annotations ??= new Annotations();
        annotations.Yaxis = WithMarks(annotations.Yaxis, LineLevelMarks,
        [
            new AnnotationsYAxis
            {
                Y = level,
                YAxisIndex = LineAxisIndex,
                BorderColor = ParetoPalette.Majority,
                StrokeDashArray = LevelDashPx,
                Label = new Label
                {
                    Text = label,
                    Position = LabelPosition.Right,
                    TextAnchor = TextAnchor.End,
                    BorderColor = "transparent",
                    Style = new Style { Background = ChartNeutrals.Background, Color = ParetoPalette.MajorityLabel, FontSize = MarkLabelFontSize },
                },
            },
        ]);
        annotations.Points = WithMarks(annotations.Points, LineLevelMarks,
        [
            new AnnotationsPoint
            {
                X = reachedAtCategory,
                Y = reachedAtValue,
                YAxisIndex = LineAxisIndex,
                Marker = new AnnotationMarker
                {
                    Size = LevelMarkerSizePx,
                    FillColor = ParetoPalette.Majority,
                    StrokeColor = ChartNeutrals.Background,
                    StrokeWidth = 2,
                },
            },
        ]);
    }

    /// <summary>Draws the line's markers at <paramref name="dataPointIndexes"/> as rings: a value that rests on
    /// too little to be read like its neighbours.</summary>
    public static void UseHollowLineMarkers<TViewModel>(
        ApexChartOptions<TViewModel> options, IEnumerable<int> dataPointIndexes, string lineColor)
        where TViewModel : class
    {
        options.Markers ??= new Markers();
        options.Markers.Discrete =
        [
            .. dataPointIndexes.Select(index => new MarkersDiscrete
            {
                SeriesIndex = LineSeriesIndex,
                DataPointIndex = index,
                FillColor = ChartNeutrals.Background,
                StrokeColor = lineColor,
                Size = HollowMarkerSizePx,
            }),
        ];
    }

    public const int MaxSlantedLabels = 40;

    private const int LineSeriesIndex = 1;
    private const int HollowMarkerSizePx = 4;

    private const int LineAxisIndex = 1;
    private const double MixedLineWidthPx = 2;
    private const double MixedLineMarkerSizePx = 3;
    private const double TotalColumnsLineWidthPx = 3;
    private const int TotalColumnsToolbarLiftPx = 12;

    /// <summary>Past 100 % the columns overlap by a pixel, which at full opacity hides the seams ApexCharts leaves
    /// between columns that merely touch.</summary>
    private const string JoinedColumnWidth = "105%";
    private const double SlantedLabelAngle = -45;
    private const double SlantedLabelsHeightPx = 110;

    // What fits in SlantedLabelsHeightPx under the slant.
    public const int SlantedLabelMaxChars = 18;
    private const double LevelDashPx = 5;
    private const double LevelMarkerSizePx = 6;
}
