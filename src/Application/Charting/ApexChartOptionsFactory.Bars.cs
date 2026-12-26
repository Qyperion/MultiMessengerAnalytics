using ApexCharts;

using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Charting;

public static partial class ApexChartOptionsFactory
{
    /// <summary>Bars keep a fixed pixel thickness: size the chart with <see cref="RankedBarChartHeight"/>.</summary>
    public static ApexChartOptions<TViewModel> CreateRankedBarOptions<TViewModel>(
        IReadOnlyCollection<string> colors,
        string nameAxisTitle,
        string valueAxisTitle,
        string? dataLabelFormatterJs = null,
        string? tooltipFormatterJs = null)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>(
            colors,
            yAxisTitle: nameAxisTitle,
            xAxisTitle: valueAxisTitle,
            horizontalBar: true);
        if (tooltipFormatterJs is not null)
            options.Tooltip.Y = new TooltipY { Formatter = tooltipFormatterJs };
        options.Legend = new Legend { Show = false };
        options.PlotOptions = new PlotOptions
        {
            Bar = new PlotOptionsBar
            {
                Horizontal = true,
                BarHeight = CssPx.Of(RankedBarThicknessPx),
            },
        };
        options.DataLabels = new DataLabels { Formatter = dataLabelFormatterJs };
        UseContrastingBarLabels(options);
        return UseCutNameAxis(options);
    }

    /// <summary>Each bar becomes a stack of the two parts its value sums up, named in a legend over the plot: give the
    /// chart <see cref="SplitBarLegendHeightPx"/> more.</summary>
    public static ApexChartOptions<TViewModel> SplitRankedBars<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        options.Chart.Stacked = true;
        options.Colors = [.. SeriesColorsPalette.CategoryPair];
        options.Legend = new Legend { Position = LegendPosition.Top, HorizontalAlign = Align.Left };
        options.Tooltip.Shared = true;
        options.Tooltip.Intersect = false;
        return options;
    }

    public const int SplitBarLegendHeightPx = 32;

    /// <summary>A horizontal bar per series in each named row, the series named in the legend.</summary>
    public static ApexChartOptions<TViewModel> CreateGroupedBarOptions<TViewModel>(
        IReadOnlyCollection<string> colors,
        string nameAxisTitle,
        string valueAxisTitle)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>(colors, yAxisTitle: nameAxisTitle, xAxisTitle: valueAxisTitle, horizontalBar: true);
        UseContrastingBarLabels(options);
        return UseCutNameAxis(options);
    }

    /// <summary>
    /// A row a full-width bar split between the series by their shares of it, so a row of a few items reads as clearly
    /// as one of a thousand. The bars are labeled with the shares; the tooltip gives each series' count and share, and
    /// the counts stay in the table beside the chart.
    /// </summary>
    public static ApexChartOptions<TViewModel> CreateShareOfRowBarOptions<TViewModel>(
        IReadOnlyCollection<string> colors,
        string nameAxisTitle,
        string valueAxisTitle)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>(
            colors, yAxisTitle: nameAxisTitle, xAxisTitle: valueAxisTitle, stacked: true, horizontalBar: true);
        options.Chart.StackType = StackType.Percent100;
        options.Xaxis.Labels.Formatter = ApexFormatterJs.PercentAxis;
        options.Xaxis.TickAmount = ShareOfRowAxisSteps;
        options.DataLabels = new DataLabels { Formatter = ApexFormatterJs.PercentUpToDecimalsFloored(0) };
        options.Tooltip.Y = new TooltipY { Formatter = ApexFormatterJs.CountWithShareOfRow };
        options.Tooltip.Shared = true;
        options.Tooltip.Intersect = false;
        UseContrastingBarLabels(options);
        return UseCutNameAxis(options);
    }

    /// <summary>Left alone, ApexCharts ticks a 0–100% axis every 5%; it steps by 1, 2 or 5 × 10ⁿ only, so four steps
    /// of 25% would come out as two of 50%.</summary>
    private const int ShareOfRowAxisSteps = 5;

    private static ApexChartOptions<TViewModel> UseCutNameAxis<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        options.Yaxis[0].Labels.MaxWidth = RankedBarNameLabelWidthPx;
        options.Yaxis[0].Labels.Formatter = ApexFormatterJs.CutName(BarLabel.NameMaxChars);
        options.Tooltip.X = new TooltipX { Formatter = ApexFormatterJs.FullCategoryName };
        return options;
    }

    /// <summary>ApexCharts sizes a name axis by the name of most UTF-16 units, not by the widest one, so a short name in
    /// letters outside the basic plane (math script, emoji) leaves a wider name cut at the chart's edge. The axis keeps
    /// <see cref="NameAxisCharWidthPx"/> per character of its longest name as shown, up to its own maximum width.</summary>
    /// <param name="cutAtChars">Where the axis cuts a name, in Unicode code points.</param>
    public static ApexChartOptions<TViewModel> FitNameAxis<TViewModel>(
        ApexChartOptions<TViewModel> options, IEnumerable<string> names, int cutAtChars = BarLabel.NameMaxChars)
        where TViewModel : class
    {
        int longest = names.Select(name => Math.Min(name.EnumerateRunes().Count(), cutAtChars)).DefaultIfEmpty().Max();
        if (longest == 0)
            return options;

        var labels = options.Yaxis[0].Labels;
        double width = longest * NameAxisCharWidthPx;
        labels.MinWidth = labels.MaxWidth is { } maxWidth ? Math.Min(width, maxWidth) : width;
        return options;
    }

    /// <summary>A column per member in the member's own color: one series, so a legend would name no one.</summary>
    public static ApexChartOptions<TViewModel> CreateMemberColumnOptions<TViewModel>(string valueAxisTitle, string memberAxisTitle)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>(yAxisTitle: valueAxisTitle, xAxisTitle: memberAxisTitle);
        options.Yaxis[0].Min = 0;
        options.Legend = new Legend { Show = false };
        return UseLabelsAboveColumns(options);
    }

    public static ApexChartOptions<TViewModel> CreateRoundedColumnOptions<TViewModel>(
        string color, string yAxisTitle, string xAxisTitle, string columnWidth)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>(colors: [color], yAxisTitle: yAxisTitle, xAxisTitle: xAxisTitle);
        options.PlotOptions = new PlotOptions { Bar = new PlotOptionsBar { BorderRadius = ColumnCornerRadiusPx, ColumnWidth = columnWidth } };
        return UseLabelsAboveColumns(options);
    }

    public static void UseContrastingBarLabels<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        options.DataLabels ??= new DataLabels();
        options.DataLabels.Style = new DataLabelsStyle { Colors = [ContrastingBarLabelColorJs] };
    }

    /// <summary>A no-op for horizontal and stacked bars, so call it after the chart is made stacked.</summary>
    public static ApexChartOptions<TViewModel> UseLabelsAboveColumns<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        if (options.PlotOptions?.Bar?.Horizontal == true || options.Chart?.Stacked == true)
            return options;

        options.PlotOptions ??= new PlotOptions();
        options.PlotOptions.Bar ??= new PlotOptionsBar();
        options.PlotOptions.Bar.DataLabels = new PlotOptionsBarDataLabels { Position = BarDataLabelPosition.Top };
        options.DataLabels ??= new DataLabels();
        options.DataLabels.OffsetY = ColumnLabelOffsetY;
        options.DataLabels.Style = new DataLabelsStyle { Colors = [AxisTextColor] };
        options.DataLabels.DropShadow = new DropShadow { Enabled = false };

        FirstYAxis(options).Max = AsJsFunction(ColumnLabelRoomMaxJs);
        return options;
    }

    /// <summary>The sum of each stack over its column. Only for a stack of counts over a few buckets: over a period
    /// axis the sums would run into one another, and a stack of shares sums to 100 % in every column.</summary>
    public static ApexChartOptions<TViewModel> ShowStackTotals<TViewModel>(
        ApexChartOptions<TViewModel> options, bool show = true, string? formatter = null)
        where TViewModel : class
    {
        options.PlotOptions ??= new PlotOptions();
        options.PlotOptions.Bar ??= new PlotOptionsBar();
        options.PlotOptions.Bar.DataLabels ??= new PlotOptionsBarDataLabels();
        options.PlotOptions.Bar.DataLabels.Total = new BarTotalDataLabels
        {
            Enabled = show,
            Formatter = formatter ?? ApexFormatterJs.DataLabel,
            Style = new BarDataLabelsStyle { Color = AxisTextColor },
        };

        FirstYAxis(options).Max = show ? AsJsFunction(ColumnLabelRoomMaxJs) : null;
        return options;
    }

    /// <summary>ApexCharts anchors a top label just inside the column's top edge.</summary>
    private const int ColumnLabelOffsetY = -20;

    /// <summary>ApexCharts keeps labels inside the plot, so the axis repeats its own round scale (about six steps of
    /// 1, 2 or 5 × 10ⁿ) over a 5 % taller peak to leave room for the tallest column's label; over a whole peak the step
    /// is whole too, so a column of one count does not end the axis at 1.2.</summary>
    private const string ColumnLabelRoomMaxJs = """
        function(max) {
            if (typeof max !== 'number' || !isFinite(max) || max <= 0) return max;
            var peak = max * 1.05;
            var rawStep = peak / 6;
            var magnitude = Math.pow(10, Math.floor(Math.log10(rawStep)));
            var leading = Math.ceil(rawStep / magnitude - 1e-9);
            var step = (leading <= 1 ? 1 : leading <= 2 ? 2 : leading <= 5 ? 5 : 10) * magnitude;
            if (Number.isInteger(max) && step < 1) step = 1;
            return parseFloat((Math.ceil(peak / step - 1e-9) * step).toPrecision(12));
        }
        """;

    /// <summary>
    /// Two series on one stack, the first with negated values: it runs left of zero and the second right, while the
    /// axis, the labels and the tooltip show magnitudes. Size the chart with <see cref="MirroredBarChartHeight"/>.
    /// </summary>
    public static ApexChartOptions<TViewModel> CreateMirroredBarOptions<TViewModel>(
        IReadOnlyCollection<string> colors,
        string categoryAxisTitle,
        string valueAxisTitle,
        double peak,
        bool percent = false,
        bool emojiCategories = false)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>(colors, xAxisTitle: valueAxisTitle, stacked: true, horizontalBar: true);
        options.Chart.Toolbar.Export = new ExportOptions { Csv = new ExportCSV { ValueFormatter = ApexFormatterJs.MagnitudeCsvValue } };
        options.PlotOptions.Bar.BarHeight = MirroredBarThickness;
        // ApexCharts hides a label wider than its bar, though this one stands beside the bar and not in it.
        options.PlotOptions.Bar.DataLabels = new PlotOptionsBarDataLabels { Position = BarDataLabelPosition.Top, HideOverflowingLabels = false };
        options.DataLabels = new DataLabels
        {
            Enabled = true,
            OffsetX = MirroredBarLabelOffsetPx,
            Formatter = percent ? ApexFormatterJs.MagnitudePercentLabel : ApexFormatterJs.MagnitudeLabel,
            Style = new DataLabelsStyle { Colors = [AxisTextColor], FontWeight = MirroredBarLabelWeight },
            DropShadow = new DropShadow { Enabled = false },
        };
        options.Xaxis.Labels.Formatter = percent ? ApexFormatterJs.MagnitudePercentAxis : ApexFormatterJs.MagnitudeAxis;
        options.Tooltip.Y.Formatter = percent ? ApexFormatterJs.MagnitudePercentTooltip : ApexFormatterJs.MagnitudeTooltip;
        options.Tooltip.Shared = true;
        options.Tooltip.Intersect = false;

        double limit = peak > 0 ? peak * MirroredBarLabelRoom : 1;
        var categoryAxis = new YAxis { Title = new AxisTitle { Text = categoryAxisTitle }, Min = -limit, Max = limit };
        if (emojiCategories)
            categoryAxis.Labels = new YAxisLabels { Style = new AxisLabelStyle { FontSize = CssPx.Of(EmojiRowLabelFontPx) } };
        options.Yaxis = [categoryAxis];
        // Twice the peak, as the steps run both ways from zero.
        if (!percent)
            UseWholeNumberTicks(options, [peak, 2 * peak]);
        return options;
    }

    public static int MirroredBarChartHeight(int rows, bool emojiCategories = false) =>
        RowChartHeight(Math.Max(1, rows), MirroredBarChromePx, emojiCategories ? MirroredBarEmojiRowPitchPx : MirroredBarRowPitchPx);

    private const string MirroredBarThickness = "76%";
    private const int MirroredBarRowPitchPx = 22;
    private const int MirroredBarEmojiRowPitchPx = 30;
    private const int MirroredBarChromePx = 110;
    private const int EmojiRowLabelFontPx = 20;
    private const string MirroredBarLabelWeight = "400";

    // ApexCharts flips the offset for a negative bar, so one value puts both sides' labels outside the bar ends.
    private const int MirroredBarLabelOffsetPx = 28;

    /// <summary>The value axis runs this much past the longest bar, so its label fits before the plot's edge.</summary>
    private const double MirroredBarLabelRoom = 1.15;

    public static int RankedBarChartHeight(int rows) =>
        RowChartHeight(Math.Max(1, rows), RankedBarChromePx, RankedBarRowPitchPx);

    public static int RowChartHeight(int rows, int chromePx, int rowPitchPx, int minPx = 0) =>
        Math.Max(minPx, chromePx + rows * rowPitchPx);

    /// <summary>Pair with <see cref="EmojiCategoryChartHeight"/>, which keeps the plot as tall as before.</summary>
    public static ApexChartOptions<TViewModel> UseEmojiCategoryLabels<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        options.Xaxis ??= new XAxis();
        options.Xaxis.Labels ??= new XAxisLabels();
        options.Xaxis.Labels.Style = new AxisLabelStyle { FontSize = CssPx.Of(EmojiAxisLabelFontPx) };
        options.Xaxis.Title?.OffsetY = EmojiAxisTitleOffsetPx;
        return options;
    }

    public static int EmojiCategoryChartHeight(int chartHeight) => chartHeight + EmojiAxisLabelExtraHeightPx;

    /// <summary>Punctuation marks are unreadable at the default label size.</summary>
    public static ApexChartOptions<TViewModel> UsePunctuationCategoryLabels<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        options.Xaxis ??= new XAxis();
        options.Xaxis.Labels = new XAxisLabels
        {
            Style = new AxisLabelStyle { FontSize = CssPx.Of(PunctuationAxisLabelFontPx), FontWeight = PunctuationAxisLabelFontWeight },
        };
        return options;
    }

    public static ApexChartOptions<ChartPoint> CreateTimeBucketHistogramOptions(
        string yAxisTitle, string xAxisTitle, IEnumerable<MinuteBucket> buckets)
    {
        var options = CreateChartOptions<ChartPoint>(
            colors: [SeriesColorsPalette.WholeConversation],
            yAxisTitle: yAxisTitle,
            xAxisTitle: xAxisTitle);
        options.PlotOptions = new PlotOptions
        {
            Bar = new PlotOptionsBar { Horizontal = false, BorderRadius = ColumnCornerRadiusPx, ColumnWidth = "70%" },
        };
        options.DataLabels = new DataLabels { Enabled = true };
        return UseWholeNumberValueAxis(UseLabelsAboveColumns(options), buckets.Select(bucket => (double)bucket.Count));
    }

    private const int EmojiAxisLabelFontPx = 26;
    private const int EmojiAxisLabelExtraHeightPx = 28;
    private const int PunctuationAxisLabelFontPx = 16;
    private const string PunctuationAxisLabelFontWeight = "600";
    private const int ColumnCornerRadiusPx = 4;

    // ApexCharts measures a row of emoji at about twice its drawn height and puts the title past the chart's bottom.
    private const int EmojiAxisTitleOffsetPx = -30;

    private const int RankedBarThicknessPx = 20;
    private const int RankedBarRowPitchPx = 32;
    private const int RankedBarChromePx = 90;

    // Names are cut by length, so the axis is wide enough to show a cut name whole.
    private const int RankedBarNameLabelWidthPx = 240;

    // Above the widest names measured at the axis's 11 px (5.9 px a character), so the estimate never cuts one.
    private const int NameAxisCharWidthPx = 7;

    /// <summary>The JS twin of <see cref="BarLabel.ColorOn"/>.</summary>
    private static readonly string ContrastingBarLabelColorJs = $$"""
        function(opts) {
            var w = opts.w;
            var point = w.config.series[opts.seriesIndex].data[opts.dataPointIndex];
            var fill = (point && point.fillColor)
                || w.globals.colors[w.config.plotOptions.bar.distributed ? opts.dataPointIndex : opts.seriesIndex];
            if (typeof fill !== 'string' || !/^#[0-9a-f]{6}$/i.test(fill)) return '{{BarLabel.Light}}';
            var channel = function(offset) {
                var c = parseInt(fill.substr(offset, 2), 16) / 255;
                return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4);
            };
            var luminance = 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5);
            return luminance > {{BarLabel.DarkFromLuminance.ToString(CultureInfo.InvariantCulture)}} ? '{{BarLabel.Dark}}' : '{{BarLabel.Light}}';
        }
        """;
}
