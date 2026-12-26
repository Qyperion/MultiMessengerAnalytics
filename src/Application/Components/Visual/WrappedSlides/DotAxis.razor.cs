using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class DotAxisComponent : ComponentBase
{
    private const int DefaultDotPixels = 16;

    // The axis is about a thousand pixels wide, so a dot of 16 takes 1.6 percent of it.
    private const double AxisPixelsPerPercent = 10;

    private const int LaneGapPixels = 2;
    private const int AxisPaddingPixels = 12;

    // Past this height the lanes close up, so a burst of messages keeps the strip on the slide.
    public const int MaxAxisPixels = 400;

    [Parameter, EditorRequired] public IReadOnlyList<WrappedDot> Dots { get; set; } = default!;

    [Parameter, EditorRequired] public TimeSpan Length { get; set; }

    [Parameter] public int DotPixels { get; set; } = DefaultDotPixels;

    public readonly record struct PlacedDot(double Left, int Lane, string Color);

    protected IReadOnlyList<PlacedDot> Placed { get; private set; } = [];

    protected string AxisStyle { get; private set; } = "";

    private int _lanes = 1;

    protected override void OnParametersSet()
    {
        Placed = Place(Dots, Length, DotPixels);
        _lanes = Placed.Count == 0 ? 1 : Placed.Max(dot => dot.Lane) + 1;
        AxisStyle = $"height: {WrappedCss.Number(AxisHeight(_lanes, DotPixels))}px; --wr-dot: {WrappedCss.Number(DotPixels)}px;";
    }

    public static IReadOnlyList<PlacedDot> Place(IReadOnlyList<WrappedDot> dots, TimeSpan length, int dotPixels = DefaultDotPixels)
    {
        // Two dots nearer than this would overlap.
        double dotWidthPercent = dotPixels / AxisPixelsPerPercent;
        var laneEnds = new List<double>();
        var placed = new List<PlacedDot>();
        foreach (var dot in dots.OrderBy(dot => dot.Time))
        {
            double left = length > TimeSpan.Zero ? Math.Clamp(dot.Time / length * 100, 0, 100) : 0;
            int lane = laneEnds.FindIndex(laneEnd => left - laneEnd >= dotWidthPercent);
            if (lane < 0)
            {
                lane = laneEnds.Count;
                laneEnds.Add(left);
            }
            else
            {
                laneEnds[lane] = left;
            }

            placed.Add(new PlacedDot(left, lane, dot.Color));
        }

        return placed;
    }

    public static double LanePitch(int lanes, int dotPixels = DefaultDotPixels) => lanes <= 1
        ? dotPixels + LaneGapPixels
        : Math.Min(dotPixels + LaneGapPixels, (MaxAxisPixels - 2.0 * AxisPaddingPixels - dotPixels) / (lanes - 1));

    public static double AxisHeight(int lanes, int dotPixels = DefaultDotPixels) =>
        2 * AxisPaddingPixels + (Math.Max(lanes, 1) - 1) * LanePitch(lanes, dotPixels) + dotPixels;

    // By the height the axis got, not the one it asked for: a slide short of room makes it lower, and the lanes close up.
    protected string DotStyle(PlacedDot dot)
    {
        double share = _lanes > 1 ? (double)dot.Lane / (_lanes - 1) : 0;
        double offset = AxisPaddingPixels - share * (2 * AxisPaddingPixels + DotPixels);
        return $"left: {WrappedCss.Number(dot.Left)}%; top: calc({WrappedCss.Number(share * 100)}% + {WrappedCss.Number(offset)}px); background: {dot.Color};";
    }
}
