using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Utilities;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class DayClockComponent : ComponentBase
{
    public const double InnerRadius = 150;
    public const double OuterRadius = 380;

    private const int Hours = 24;
    private const double EmptyStub = 4;
    private const double LabelRadius = OuterRadius + 36;
    private const double Extent = 440;
    private const int LabelEveryHours = 3;

    // Fractions of an hour's slot.
    private const double SlotMargin = 0.02;
    private const double SeriesGap = 0.04;

    /// <summary>One or two series of 24 values, midnight first.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<WrappedSeries> Series { get; set; } = default!;

    /// <summary>Sizes each series by its own shares, so a member's few messages compare with a group's many.</summary>
    [Parameter] public bool AsShares { get; set; }

    protected sealed record Sector(string Path, string Style, string Title, bool IsEmpty);

    protected sealed record Tick(string X, string Y, string Label);

    protected IReadOnlyList<Sector> Sectors { get; private set; } = [];
    protected IReadOnlyList<Tick> Ticks { get; private set; } = [];

    protected static string ViewBox => string.Create(CultureInfo.InvariantCulture, $"{-Extent} {-Extent} {2 * Extent} {2 * Extent}");
    protected static string FaceRadius => WrappedCss.Number(InnerRadius - 6);
    protected string CaptionY => WrappedCss.Number(-12 - 18 * Series.Count);
    protected string NameY(int index) => WrappedCss.Number(26 + 34 * index - 18 * (Series.Count - 1));
    protected static string NameStyle(WrappedSeries series) => $"fill: {series.Color};";

    protected override void OnParametersSet()
    {
        var measures = Series.Select(series => MeasuresOf(series.Values, AsShares)).ToList();
        double max = measures.SelectMany(values => values).DefaultIfEmpty().Max();
        Sectors = Series
            .SelectMany((series, seriesIndex) => Enumerable.Range(0, Hours).Select(hour =>
            {
                int value = series.Values[hour];
                var (start, end) = AnglesOf(hour, seriesIndex, Series.Count);
                return new Sector(
                    SectorPath(start, end, RadiusOf(measures[seriesIndex][hour], max)),
                    $"fill: {series.Color};",
                    $"{ClockFormat.Hour(hour)} — {series.Name}: {NumberFormat.Quantity(value, "message")}",
                    value == 0);
            }))
            .ToList();

        Ticks = Enumerable.Range(0, Hours / LabelEveryHours)
            .Select(step => step * LabelEveryHours)
            .Select(hour =>
            {
                var (x, y) = PointAt(SlotAngle * (hour + 0.5), LabelRadius);
                return new Tick(WrappedCss.Number(x), WrappedCss.Number(y), ClockFormat.HourOfDay(hour));
            })
            .ToList();
    }

    private static double SlotAngle => 2 * Math.PI / Hours;

    public static IReadOnlyList<double> MeasuresOf(IReadOnlyList<int> values, bool asShares)
    {
        int total = values.Sum();
        return values.Select(value => asShares ? (total > 0 ? (double)value / total : 0) : value).ToList();
    }

    public static double RadiusOf(double value, double max) =>
        value > 0 && max > 0 ? InnerRadius + (OuterRadius - InnerRadius) * value / max : InnerRadius + EmptyStub;

    /// <summary>Radians, clockwise from the top.</summary>
    public static (double Start, double End) AnglesOf(int hour, int seriesIndex, int seriesCount)
    {
        double width = (1 - 2 * SlotMargin - SeriesGap * (seriesCount - 1)) / seriesCount;
        double start = hour + SlotMargin + seriesIndex * (width + SeriesGap);
        return (start * SlotAngle, (start + width) * SlotAngle);
    }

    public static string SectorPath(double start, double end, double radius)
    {
        var (innerStartX, innerStartY) = PointAt(start, InnerRadius);
        var (outerStartX, outerStartY) = PointAt(start, radius);
        var (outerEndX, outerEndY) = PointAt(end, radius);
        var (innerEndX, innerEndY) = PointAt(end, InnerRadius);
        string r = WrappedCss.Number(radius);
        string inner = WrappedCss.Number(InnerRadius);
        return $"M{P(innerStartX, innerStartY)} L{P(outerStartX, outerStartY)} A{r},{r} 0 0 1 {P(outerEndX, outerEndY)} " +
               $"L{P(innerEndX, innerEndY)} A{inner},{inner} 0 0 0 {P(innerStartX, innerStartY)} Z";
    }

    /// <summary>SVG coordinates (y down); the angle runs clockwise from the top.</summary>
    public static (double X, double Y) PointAt(double angle, double radius) =>
        (radius * Math.Sin(angle), -radius * Math.Cos(angle));

    private static string P(double x, double y) => $"{WrappedCss.Number(x)},{WrappedCss.Number(y)}";
}
