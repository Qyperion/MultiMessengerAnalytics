using ApexCharts;

using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.Application.Charting;

public static partial class ApexChartOptionsFactory
{
    internal static decimal RoundChartValue(double value, int decimals, MidpointRounding mode = MidpointRounding.ToEven)
    {
        // Keep the decimal midpoint used before .NET 11 exposed the binary approximation in the cast.
        var decimalValue = decimal.Parse(value.ToString("G15", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        return Math.Round(decimalValue, decimals, mode);
    }

    public static ApexChartOptions<TViewModel> CreateChartOptions<TViewModel>(
        IReadOnlyCollection<string>? colors = null,
        string? yAxisTitle = null,
        string? xAxisTitle = null,
        bool stacked = false,
        bool? horizontalBar = null)
        where TViewModel : class
    {
        var options = new ApexChartOptions<TViewModel>();

        if (colors is not null)
            options.Colors = [.. colors];

        options.Legend = new Legend { Position = LegendPosition.Bottom };

        if (yAxisTitle is not null)
            options.Yaxis =
            [
                new YAxis
                {
                    Title = new AxisTitle { Text = yAxisTitle },
                    Labels = new YAxisLabels { Formatter = ApexFormatterJs.ValueAxis },
                    ForceNiceScale = StepWholeCountsByOne,
                },
            ];

        if (xAxisTitle is not null)
            options.Xaxis = new XAxis { Title = new AxisTitle { Text = xAxisTitle } };

        options.Chart = new Chart
        {
            Stacked = stacked,
            DefaultLocale = "en",
            Locales = [BuildEnLocale()],
        };
        UseToolbar(options, zoom: false);

        options.Tooltip = new Tooltip
        {
            Y = new TooltipY { Formatter = ApexFormatterJs.Tooltip },
        };

        // A smooth curve would show rises and dips between two periods that the data does not have.
        options.Stroke = new Stroke { Curve = Curve.Straight };

        if (horizontalBar.HasValue)
            options.PlotOptions = new PlotOptions
            {
                Bar = new PlotOptionsBar { Horizontal = horizontalBar.Value }
            };

        // A horizontal bar swaps the axes: the values run along X, and the Y formatter only ever sees category names.
        if (horizontalBar == true)
        {
            options.Xaxis ??= new XAxis();
            options.Xaxis.Labels = new XAxisLabels { Formatter = ApexFormatterJs.ValueAxis };
        }

        return options;
    }

    /// <summary>With the nice scale forced, ApexCharts steps an axis of whole-number data by 1 where its own steps would
    /// fall between the counts ("0.5", "1.5"); an axis of data with decimals — a share, an average — keeps its steps.</summary>
    private const bool StepWholeCountsByOne = true;

    /// <param name="donutTotalLabel">What a donut's slices add up to ("Media files", "Calls"): named in its hole over
    /// the sum, which no hovered or clicked slice replaces: a slice's count is in its tooltip. Leave it out for a pie and
    /// for a donut of shares, whose sum says nothing.</param>
    public static ApexChartOptions<TViewModel> CreateCircularChartOptions<TViewModel>(
        IReadOnlyCollection<string>? colors = null, string? donutTotalLabel = null)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>(colors);
        options.Chart.Toolbar = new Toolbar { Show = false };
        if (donutTotalLabel is not null)
            options.PlotOptions = new PlotOptions { Pie = new PlotOptionsPie { Donut = new PlotOptionsDonut { Labels = DonutCenter(donutTotalLabel) } } };

        // A slice hidden from the legend would redraw the rest as 100% and contradict the numbers beside the chart.
        options.Legend = new Legend
        {
            Position = CircularLegendPosition,
            OnItemClick = new LegendOnItemClick { ToggleDataSeries = false },
        };
        return options;
    }

    public const LegendPosition CircularLegendPosition = LegendPosition.Right;

    /// <summary>The sum stays in the hole: a slice clicked there would keep its own count in its place until clicked
    /// again. ApexCharts draws the sum's number in the value's style.</summary>
    private static DonutLabels DonutCenter(string totalLabel) => new()
    {
        Show = true,
        Value = new DonutLabelValue
        {
            FontSize = DonutCenterValueFontSize,
            FontWeight = DonutCenterFontWeight,
            Color = AxisTextColor,
        },
        Total = new DonutLabelTotal
        {
            Show = true,
            ShowAlways = true,
            Label = totalLabel,
            FontSize = DonutCenterNameFontSize,
            FontWeight = DonutCenterFontWeight,
            Color = ChartNeutrals.SecondaryLabel,
            Formatter = DonutTotalJs,
        },
    };

    private const string DonutCenterNameFontSize = "14px";
    private const string DonutCenterValueFontSize = "24px";
    private const string DonutCenterFontWeight = "400";

    private const string DonutTotalJs = """
        function(w) {
            var total = w.globals.seriesTotals.reduce(function(sum, value) { return sum + value; }, 0);
            return regionalFormat.number(total, 0);
        }
        """;

    public static ApexChartOptions<TViewModel> CreateMarkedLineChartOptions<TViewModel>(
        string yAxisTitle,
        string xAxisTitle,
        IReadOnlyCollection<string>? colors = null)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>(
            colors,
            yAxisTitle: yAxisTitle,
            xAxisTitle: xAxisTitle);

        options.Markers = new Markers { Size = 4 };
        return options;
    }

    public static ApexChartOptions<TViewModel> CreatePercentChartOptions<TViewModel>(
        IReadOnlyCollection<string> colors,
        string yAxisTitle,
        string? xAxisTitle = null,
        bool stacked = false)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>(colors, yAxisTitle: yAxisTitle, xAxisTitle: xAxisTitle, stacked: stacked);
        return WithOneDecimalShareTooltip(UseHundredPercentAxis(options));
    }

    /// <param name="fromZero">For a line of shares: left alone, ApexCharts starts the axis near its lowest value.</param>
    public static ApexChartOptions<TViewModel> UseHundredPercentAxis<TViewModel>(ApexChartOptions<TViewModel> options, bool fromZero = false)
        where TViewModel : class
    {
        if (options.Yaxis is not { Count: > 0 })
            return options;

        if (fromZero)
            options.Yaxis[0].Min = 0;
        options.Yaxis[0].Max = 100;
        return options;
    }

    /// <summary>For a chart whose values are shares rounded to two decimals: the axis ticks and the tooltip both end
    /// in "%".</summary>
    public static ApexChartOptions<TViewModel> UsePercentAxisAndTooltip<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class =>
        UseAxisAndTooltipFormatters(options, ApexFormatterJs.PercentAxis, ApexFormatterJs.PercentTooltip);

    private static ApexChartOptions<TViewModel> UseAxisAndTooltipFormatters<TViewModel>(
        ApexChartOptions<TViewModel> options, string axisFormatterJs, string tooltipFormatterJs)
        where TViewModel : class
    {
        options.Yaxis[0].Labels ??= new YAxisLabels();
        options.Yaxis[0].Labels.Formatter = axisFormatterJs;
        options.Tooltip ??= new Tooltip();
        options.Tooltip.Y = new TooltipY { Formatter = tooltipFormatterJs };
        return options;
    }

    /// <summary>Writes a point's note after its value in the tooltip: <paramref name="notesBySeries"/> holds a note, or
    /// null, for every point of every series in their order.</summary>
    public static ApexChartOptions<TViewModel> WithPointNotesInTooltip<TViewModel>(
        ApexChartOptions<TViewModel> options, IReadOnlyList<IReadOnlyList<string?>> notesBySeries)
        where TViewModel : class
    {
        options.Tooltip ??= new Tooltip();
        options.Tooltip.Y = new TooltipY
        {
            Formatter = PointNotesJs
                .Replace(PointNotesPlaceholder, JsonSerializer.Serialize(notesBySeries))
                .Replace(InnerFormatterPlaceholder, options.Tooltip.Y?.Formatter ?? "null"),
        };
        return options;
    }

    private const string PointNotesPlaceholder = "POINT_NOTES";

    private const string PointNotesJs = """
        (function () {
            var inner = INNER_FORMATTER;
            var notes = POINT_NOTES;
            return function (val, opts) {
                var text = inner ? inner(val, opts) : val;
                var series = opts ? notes[opts.seriesIndex] : null;
                var note = series ? series[opts.dataPointIndex] : null;
                return note ? text + ' · ' + note : text;
            };
        })()
        """;

    /// <summary>For a chart whose values are shares rounded to two decimals: its tooltip writes them with "%".</summary>
    public static ApexChartOptions<TViewModel> WithShareTooltip<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        options.Tooltip.Y = new TooltipY { Formatter = ApexFormatterJs.ShareTooltip };
        return options;
    }

    /// <summary>For a chart of shares shown to one decimal: "6,5%", not "6,50%"; a share above zero but under 0,1 reads
    /// "&lt;0,1%", never "0%".</summary>
    public static ApexChartOptions<TViewModel> WithOneDecimalShareTooltip<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        options.Tooltip.Y = new TooltipY { Formatter = ApexFormatterJs.PercentUpToDecimalsFloored(1) };
        return options;
    }

    /// <param name="valueFormatterJs">A cell's value in its label and in its tooltip.</param>
    /// <param name="showLegend">Off where the rows' own colors stand for something a legend of rows cannot say.</param>
    public static ApexChartOptions<TViewModel> CreateHeatmapOptions<TViewModel>(
        IReadOnlyCollection<string>? colors = null,
        IReadOnlyCollection<string>? dataLabelColors = null,
        string? gridBorderColor = null,
        bool rowsOnOwnScale = false,
        bool showDataLabels = true,
        (string Label, string Tooltip)? valueFormatterJs = null,
        bool showLegend = true)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>(colors);
        if (!showLegend)
            options.Legend = new Legend { Show = false };
        if (valueFormatterJs is { } formatters)
            options.Tooltip.Y = new TooltipY { Formatter = formatters.Tooltip };

        if (rowsOnOwnScale)
        {
            options.PlotOptions ??= new PlotOptions();
            options.PlotOptions.Heatmap = new PlotOptionsHeatmap { Distributed = true };
        }

        options.DataLabels = new DataLabels
        {
            Enabled = showDataLabels,
            Formatter = valueFormatterJs?.Label ?? ApexFormatterJs.DataLabel,
            Style = dataLabelColors is null
                ? null
                : new DataLabelsStyle { Colors = [.. dataLabelColors] },
        };

        if (gridBorderColor is not null)
        {
            options.Grid = new Grid
            {
                Position = GridPosition.Front,
                Show = true,
                BorderColor = gridBorderColor,
                Xaxis = new GridXAxis { Lines = new Lines { Show = true } },
                Yaxis = new GridYAxis { Lines = new Lines { Show = true } },
            };
        }

        return options;
    }

    public static int HeatmapChartHeight(int rows) =>
        RowChartHeight(Math.Max(1, rows), HeatmapChromePx, HeatmapRowPitchPx);

    /// <summary>The toolbar above a heatmap's plot and the column labels under it.</summary>
    private const int HeatmapChromePx = 110;

    private const int HeatmapRowPitchPx = 34;

    /// <summary>ApexCharts' own color for axis labels and titles.</summary>
    public const string AxisTextColor = "#373d3f";

    /// <summary>ApexCharts itself keeps the zoom tools off bar charts.</summary>
    private static void UseToolbar<TViewModel>(ApexChartOptions<TViewModel> options, bool zoom)
        where TViewModel : class
    {
        options.Chart ??= new Chart();
        if (options.Chart.Toolbar is { Show: false })
            return;

        options.Chart.Toolbar = new Toolbar
        {
            Show = true,
            Tools = new Tools
            {
                Download = true,
                Selection = false,
                Zoom = zoom,
                Zoomin = zoom,
                Zoomout = zoom,
                Pan = zoom,
                Reset = zoom,
            },
        };
        options.Chart.Zoom = new Zoom { Enabled = zoom };
    }

    private static ChartLocale BuildEnLocale() => new()
    {
        Name = "en",
        Options = new LocaleOptions
        {
            ShortMonths = [.. CalendarNames.ShortMonths],
            Months = [.. CalendarNames.Months],
            ShortDays = [.. CalendarNames.ShortDaysSundayFirst],
            Days = [.. CalendarNames.DaysSundayFirst],
        },
    };
}
