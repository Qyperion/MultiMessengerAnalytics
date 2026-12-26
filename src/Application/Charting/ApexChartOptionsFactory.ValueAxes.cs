using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Charting;

public static partial class ApexChartOptionsFactory
{
    /// <summary>Mutates the options in place; pair with <c>@key="@scaleMode"</c> to force a re-render.</summary>
    /// <param name="highest">The tallest column. Under a handful ApexCharts refuses the log scale yet keeps the axis from one,
    /// and a column of 3 reaches the tick of 4; such counts stay on the linear axis.</param>
    public static void ApplyScaleMode<TViewModel>(
        ApexChartOptions<TViewModel> options,
        DistributionScaleMode mode,
        string baseYTitle,
        int highest)
        where TViewModel : class
    {
        if (options.Yaxis is null || options.Yaxis.Count == 0)
            return;

        var y = options.Yaxis[0];
        bool logarithmic = mode == DistributionScaleMode.Log && highest > MostCountsWithoutLogScale;
        y.Logarithmic = logarithmic;
        // From log(min) the range collapses and tick labels stack when min and max share an order of magnitude.
        y.Min = logarithmic ? 1 : null;
        // Without the nice scale ApexCharts splits the log range evenly and labels "126,3", "11,2" on a count axis,
        // and steps a linear axis of a few counts by halves.
        y.ForceNiceScale = StepWholeCountsByOne;
        y.Title ??= new AxisTitle();
        y.Title.Text = mode == DistributionScaleMode.Percent ? $"{baseYTitle} %" : baseYTitle;
        if (mode == DistributionScaleMode.Percent)
            UsePercentAxisAndTooltip(options);
        else
            UseAxisAndTooltipFormatters(options, ApexFormatterJs.ValueAxis, ApexFormatterJs.Tooltip);
        (options.DataLabels ??= new DataLabels()).Formatter = ScaleModeLabel(mode);
    }

    // ApexCharts' own limit: an axis from 1 must span more than 5.
    private const int MostCountsWithoutLogScale = 6;

    /// <summary>A value label as its axis reads it: a share in the Percent mode, to the two decimals it is rounded to.</summary>
    public static string ScaleModeLabel(DistributionScaleMode mode) =>
        mode == DistributionScaleMode.Percent ? ApexFormatterJs.PercentFixedFloored(2) : ApexFormatterJs.DataLabel;

    /// <summary>Percent rounds to two decimals so 0,01 % buckets remain visible.</summary>
    public static decimal ScaleY(int count, int total, DistributionScaleMode mode) =>
        mode == DistributionScaleMode.Percent && total > 0
            ? Math.Round(count * 100m / total, 2, MidpointRounding.ToEven)
            : count;

    /// <summary>Left alone, ApexCharts labels a small integer range 0, 0.1 … 1.9.</summary>
    public static void UseWholeNumberTicks<TViewModel>(ApexChartOptions<TViewModel> options, IEnumerable<double> values)
        where TViewModel : class
    {
        var list = values.ToList();
        if (list.Count == 0 || list.Any(value => value % 1 != 0) || list.Max() > WholeNumberTicksMaxValue)
            return;

        options.Xaxis ??= new XAxis();
        options.Xaxis.StepSize = 1;
    }

    /// <summary>Call after <see cref="UseLabelsAboveColumns{TViewModel}"/>: the axis then ends a step higher to keep
    /// the tallest label's room.</summary>
    public static ApexChartOptions<TViewModel> UseWholeNumberValueAxis<TViewModel>(ApexChartOptions<TViewModel> options, IEnumerable<double> values)
        where TViewModel : class
    {
        bool labelsAboveColumns = options.PlotOptions?.Bar?.DataLabels?.Position == BarDataLabelPosition.Top;
        if (ValueAxisMath.WholeNumberAxis(values, labelsAboveColumns) is not { } axis)
            return options;

        var yAxis = FirstYAxis(options);
        yAxis.Min = axis.Min;
        yAxis.Max = axis.Max;
        yAxis.TickAmount = axis.TickAmount;
        yAxis.ForceNiceScale = false;
        return options;
    }

    /// <summary>Left alone, ApexCharts starts the axis of values far from zero just below the lowest: a fall from 163 to
    /// 101 then reads as a halving. For an amount, a count or a typical value, never for a change that can go negative.</summary>
    public static ApexChartOptions<TViewModel> StartValueAxisAtZero<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        FirstYAxis(options).Min = 0;
        return options;
    }

    /// <summary>Left alone, ApexCharts fills a small range with up to 25 ticks mixing "0", "0.1" and "0.11". The caller
    /// decides the metric has decimals: a period's values may all come out whole and still need the axis.</summary>
    public static ApexChartOptions<TViewModel> UseRoundFractionalAxis<TViewModel>(ApexChartOptions<TViewModel> options, IEnumerable<double> values)
        where TViewModel : class
    {
        if (ValueAxisMath.RoundFractionalAxis(values) is not { } axis)
            return options;

        return UseValueAxis(options, axis, ApexFormatterJs.FixedDecimals(axis.Decimals));
    }

    /// <summary>Left alone, ApexCharts steps a span of time by round numbers of its unit, so its ticks read "50s",
    /// "1m 40s", "2m 30s".</summary>
    public static ApexChartOptions<TViewModel> UseRoundDurationAxis<TViewModel>(
        ApexChartOptions<TViewModel> options, IEnumerable<double> values, int secondsPerUnit, string durationFormatter)
        where TViewModel : class =>
        ValueAxisMath.RoundDurationAxis(values, secondsPerUnit) is { } axis
            ? UseValueAxis(options, axis, durationFormatter)
            : options;

    private static ApexChartOptions<TViewModel> UseValueAxis<TViewModel>(
        ApexChartOptions<TViewModel> options, RoundValueAxis axis, string formatter)
        where TViewModel : class
    {
        if (options.PlotOptions?.Bar?.Horizontal == true)
        {
            options.Xaxis ??= new XAxis();
            options.Xaxis.Min = 0;
            options.Xaxis.Max = axis.Max;
            options.Xaxis.TickAmount = axis.TickAmount;
            options.Xaxis.Labels ??= new XAxisLabels();
            options.Xaxis.Labels.Formatter = formatter;
            return options;
        }

        var yAxis = FirstYAxis(options);
        yAxis.Min = 0;
        yAxis.Max = axis.Max;
        yAxis.TickAmount = axis.TickAmount;
        yAxis.ForceNiceScale = false;
        yAxis.Labels ??= new YAxisLabels();
        yAxis.Labels.Formatter = formatter;
        return options;
    }

    /// <summary>The x values are <see cref="ChartTime.AxisMs"/>.</summary>
    public static void UseDateTimeAxis<TViewModel>(ApexChartOptions<TViewModel> options, int pointCount)
        where TViewModel : class
    {
        options.Xaxis ??= new XAxis();
        options.Xaxis.Type = XAxisType.Datetime;
        options.Tooltip ??= new Tooltip();
        options.Tooltip.X = new TooltipX { Formatter = UtcDateFormatJs };
        UseToolbar(options, zoom: pointCount >= ZoomablePeriodCount);
    }

    /// <summary>Values are <see cref="ChartTime.AxisMs"/>. Ticks are spaced evenly in milliseconds while years are not,
    /// so a label rounds to the nearest year. A year of room tops the year of <paramref name="last"/>, so the points of its
    /// last days stand a step below the frame instead of on it; the years past <paramref name="last"/> are not
    /// labeled.</summary>
    public static void UseYearValueAxis<TViewModel>(ApexChartOptions<TViewModel> options, DateTime first, DateTime last)
        where TViewModel : class
    {
        int firstYear = first.Year;
        int endYear = last.Year + 1 + YearAxisRoomYears;

        var axis = options.Yaxis[0];
        axis.Min = ChartTime.AxisMs(new DateTime(firstYear, 1, 1));
        axis.Max = ChartTime.AxisMs(new DateTime(endYear, 1, 1));
        axis.TickAmount = endYear - firstYear;
        axis.ForceNiceScale = false;
        axis.Labels ??= new YAxisLabels();
        axis.Labels.Formatter = NearestYearFormatJs.Replace(
            LastValuePlaceholder, ChartTime.AxisMs(last).ToString(CultureInfo.InvariantCulture));

        options.Tooltip ??= new Tooltip();
        options.Tooltip.Y = new TooltipY { Formatter = UtcDateFormatJs };
    }

    /// <summary>The x axis of <see cref="UseDateTimeAxis{TViewModel}"/> from the first day of the year of
    /// <paramref name="first"/>, with the year of room <see cref="UseYearValueAxis{TViewModel}"/> leaves past
    /// <paramref name="last"/>. From any other day ApexCharts still labels the year the axis starts in, left of the
    /// plot.</summary>
    public static void UseYearDateTimeRange<TViewModel>(ApexChartOptions<TViewModel> options, DateTime first, DateTime last)
        where TViewModel : class
    {
        options.Xaxis ??= new XAxis();
        options.Xaxis.Min = ChartTime.ExactAxisMs(new DateTime(first.Year, 1, 1));
        options.Xaxis.Max = ChartTime.ExactAxisMs(new DateTime(last.Year + 1 + YearAxisRoomYears, 1, 1));
    }

    private const int YearAxisRoomYears = 1;

    /// <summary>Ends the axis at the top of <paramref name="cap"/> and marks each category whose value rises above it with "▲" and
    /// that value; <c>wwwroot/js/partial-periods.js</c> cuts the lines at the top of the plot. Call after
    /// <see cref="MarkPartialPeriods"/>, which writes the tooltip's title formatter anew.</summary>
    public static void CapValueAxis<TViewModel>(
        ApexChartOptions<TViewModel> options,
        RoundValueAxis cap,
        IEnumerable<(string Category, double Value)> points,
        Func<double, string> valueText)
        where TViewModel : class
    {
        UseValueAxis(options, cap, ApexFormatterJs.FixedDecimals(cap.Decimals));
        WrapTooltipTitle(options, SameTitleJs, CappedAxisMarkJs);

        var annotations = options.Annotations ??= new Annotations();
        annotations.Points = WithMarks(annotations.Points, OutlierMarks, points
            .Where(point => point.Value > cap.Max)
            .Select(point => new AnnotationsPoint
            {
                X = point.Category,
                Y = cap.Max * OutlierMarkerHeight,
                Marker = new AnnotationMarker
                {
                    Size = 6,
                    FillColor = ChartNeutrals.Background,
                    StrokeColor = OutlierMarkerColor,
                    StrokeWidth = 2,
                },
                Label = new Label
                {
                    Text = $"▲ {valueText(point.Value)}",
                    OffsetY = OutlierLabelOffsetY,
                    BorderColor = OutlierMarkerColor,
                    Style = new Style { Background = ChartNeutrals.Background, Color = OutlierLabelColor, FontSize = MarkLabelFontSize },
                },
            }));
    }

    private const string SameTitleJs = "function (title) { return title; }";
    private const string CappedAxisMarkJs = "{ cappedAxis: true }";

    /// <summary>ApexCharts drops a point annotation exactly on the axis maximum as clipped.</summary>
    private const double OutlierMarkerHeight = 0.999;

    private const string OutlierMarkerColor = AntPresetColors.Volcano6;
    private const string OutlierLabelColor = AntPresetColors.Volcano7;

    /// <summary>Below the marker: above it, the plot's edge would cut the label.</summary>
    private const int OutlierLabelOffsetY = 22;

    private const int WholeNumberTicksMaxValue = 20;

    /// <summary>The axis the first series is measured on, added when the options have none yet.</summary>
    private static YAxis FirstYAxis<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        options.Yaxis ??= [];
        if (options.Yaxis.Count == 0)
            options.Yaxis.Add(new YAxis());

        return options.Yaxis[0];
    }
}
