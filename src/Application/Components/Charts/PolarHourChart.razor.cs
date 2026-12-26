using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>
/// Up to three polar systems share one circle. The bars stand on a category angle axis, whose bands put 00 at the top.
/// A line closes its loop only on a value axis, turned by half a band to meet the bars' centers. The ring labels ride
/// a third, hidden system turned to the day's quietest hour.
/// </summary>
public class PolarHourChartComponent : ComponentBase
{
    private const double BandDegrees = 360.0 / HourClock.Hours;
    private const double TopDegrees = 90;

    private const int BarsPolar = 0;
    private const int LinesPolar = 1;

    private const string InnerRadius = "14%";
    private const string OuterRadius = "80%";
    private const string CenterX = "50%";
    private const string CenterY = "54%";

    private const string BarGap = "0%";
    private const string BarCategoryGap = "14%";

    private const double BarsBehindLinesOpacity = 0.45;

    private const double LineWidthPx = 2;
    private const double EmphasizedLineWidthPx = 4;
    private const double PointSizePx = 4;
    private const double LinesZ = 5;
    private const double RingLabelsZ = 10;
    private const int RingLabelFontPx = 11;

    private static readonly string[] Hours = [.. Enumerable.Range(0, HourClock.Hours).Select(ClockFormat.HourOfDay)];

    /// <summary>Kept by the caller between renders: a new instance redraws the chart.</summary>
    [Parameter, EditorRequired] public HourClock Clock { get; set; } = default!;

    [Parameter] public int Height { get; set; } = ChartHeights.Radar;
    [Parameter, EditorRequired] public string EmptyText { get; set; } = string.Empty;

    protected string ChartHeight => CssPx.Of(Height);

    protected ChartOptions? Options { get; private set; }

    private readonly ReferenceCached<HourClock, ChartOptions?> _options = new();

    protected override void OnParametersSet() => Options = _options.Get(Clock, clock => clock.HasMessages ? Build(clock) : null);

    private static ChartOptions Build(HourClock clock)
    {
        bool hasLines = clock.Lines.Count > 0;
        int ringLabelsPolar = hasLines ? LinesPolar + 1 : BarsPolar + 1;
        var series = clock.Bars.Concat(clock.Lines).ToList();

        var options = new ChartOptions
        {
            Tooltip = new TooltipOption { Trigger = "item", Formatter = ChartCallbacks.HourShareTooltip },
            Polar = Enumerable.Range(0, ringLabelsPolar + 1).Select(_ => Circle()).ToArray(),
            AngleAxis = AngleAxes(clock, hasLines, ringLabelsPolar),
            RadiusAxis = RadiusAxes(clock, hasLines, ringLabelsPolar),
            Series =
            [
                .. clock.Bars.Select(bar => Bar(bar, behindLines: hasLines)),
                .. clock.Lines.Select(Line),
            ],
        };

        // One series is named by the card around it.
        if (series.Count > 1)
            options.Legend = new ScrollableLegendOption { Data = [.. series.Select(item => (LegendDataItem?)item.Name)], Top = 0 };

        return options;
    }

    private static PolarOption Circle() => new()
    {
        Radius = [InnerRadius, OuterRadius],
        Center = [CenterX, CenterY],
    };

    private static AngleAxisOption?[] AngleAxes(HourClock clock, bool hasLines, int ringLabelsPolar)
    {
        var hours = new AngleAxisCategoryOption
        {
            PolarIndex = BarsPolar,
            Data = [.. Hours.Select(hour => (CategoryAxisDataItemOption?)hour)],
            StartAngle = TopDegrees + BandDegrees / 2,
            AxisTick = new CategoryAxisTickOption { Show = false },
            AxisLine = EChartAxisStyle.Line(),
            AxisLabel = new CategoryAxisLabelOption { Color = ChartNeutrals.AxisLabel },
            SplitLine = EChartAxisStyle.ShownSplitLine(ChartNeutrals.FaintSplitLine),
        };
        var ringLabels = HiddenHours(ringLabelsPolar, TopDegrees + BandDegrees / 2 - clock.QuietestHourStart * BandDegrees);
        return hasLines ? [hours, HiddenHours(LinesPolar, TopDegrees), ringLabels] : [hours, ringLabels];
    }

    private static AngleAxisValueOption HiddenHours(int polar, double startAngle) => new()
    {
        PolarIndex = polar,
        Min = 0,
        Max = HourClock.Hours,
        StartAngle = startAngle,
        Show = false,
    };

    private static RadiusAxisOption?[] RadiusAxes(HourClock clock, bool hasLines, int ringLabelsPolar)
    {
        var rings = Shares(clock, BarsPolar);
        rings.AxisLine = new AxisLineOption { Show = false };
        rings.AxisTick = new AxisTickOption { Show = false };
        rings.AxisLabel = new ValueAxisLabelOption { Show = false };
        rings.SplitLine = EChartAxisStyle.SplitLine();

        var ringLabels = Shares(clock, ringLabelsPolar);
        ringLabels.Z = RingLabelsZ;
        ringLabels.AxisLine = new AxisLineOption { Show = false };
        ringLabels.AxisTick = new AxisTickOption { Show = false };
        ringLabels.SplitLine = new SplitLineOption { Show = false };
        ringLabels.AxisLabel = new ValueAxisLabelOption
        {
            Formatter = ChartCallbacks.PercentTick,
            Color = ChartNeutrals.SecondaryLabel,
            FontSize = RingLabelFontPx,
            BackgroundColor = ChartNeutrals.LabelBackdrop,
            Padding = [1, 3],
            ShowMinLabel = false,
            HideOverlap = true,
        };

        if (!hasLines)
            return [rings, ringLabels];

        var lines = Shares(clock, LinesPolar);
        lines.Show = false;
        return [rings, lines, ringLabels];
    }

    // Every system repeats the same scale, or a line would not meet the ring its value names.
    private static RadiusAxisValueOption Shares(HourClock clock, int polar) => new()
    {
        PolarIndex = polar,
        Min = 0,
        Max = clock.RingMax,
        Interval = clock.RingStep,
    };

    private static BarSeriesOption Bar(HourClockSeries series, bool behindLines) => new()
    {
        Name = series.Name,
        CoordinateSystem = "polar",
        PolarIndex = BarsPolar,
        BarGap = BarGap,
        BarCategoryGap = BarCategoryGap,
        ItemStyle = new BarItemStyleOption { Color = series.Color, Opacity = behindLines ? BarsBehindLinesOpacity : null },
        Data =
        [
            .. series.Shares.Select((share, hour) => series.Messages is { } messages
                ? new BarDataItemOption { Value = Share(share), AdditionalProperties = { [ChartCallbacks.TooltipLinesField] = MessagesLine(messages[hour]) } }
                : (BarSeriesOptionDataItem?)Share(share)),
        ],
    };

    // A point is [share, hour]; the loop ends where it began, at hour 24.
    private static LineSeriesOption Line(HourClockSeries series) => new()
    {
        Name = series.Name,
        CoordinateSystem = "polar",
        PolarIndex = LinesPolar,
        Symbol = "circle",
        SymbolSize = PointSizePx,
        Z = LinesZ,
        LineStyle = new LineStyleOption { Color = series.Color, Width = series.Emphasized ? EmphasizedLineWidthPx : LineWidthPx },
        ItemStyle = new ItemStyleOption { Color = series.Color },
        Data =
        [
            .. series.Shares.Append(series.Shares[0]).Select((share, hour) => series.Messages is { } messages
                ? new LineDataItemOption
                {
                    Value = new OptionDataValue?[] { Share(share), hour },
                    AdditionalProperties = { [ChartCallbacks.TooltipLinesField] = MessagesLine(messages[hour % HourClock.Hours]) },
                }
                : (LineSeriesOptionDataItem?)new OptionDataValue?[] { Share(share), hour }),
        ],
    };

    private static double Share(double share) => Math.Round(share, 2, MidpointRounding.ToEven);

    private static EChartsValue MessagesLine(int messages) => EChartsValue.From<string[]>([NumberFormat.Quantity(messages, "message")]);
}
