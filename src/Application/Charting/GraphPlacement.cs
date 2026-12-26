using BlazorECharts.Options;

namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>Draws a <see cref="ForceDirectedLayout"/> at the size it was made for, whatever the chart's width: ECharts fits
/// the nodes' own box, not the layout's frame, into the sides of the series, and left alone stretches it to all four of them,
/// circles into ellipses.</summary>
public static class GraphPlacement
{
    /// <summary>A frame height in the coordinates the nodes carry.</summary>
    private const double FrameHeightUnits = 1000;

    public static double Coordinate(double position) => Math.Round(position * FrameHeightUnits, 1, MidpointRounding.ToEven);

    /// <summary>Centers the nodes between <paramref name="leftPx"/> and <paramref name="rightPx"/>, the room their labels
    /// take, and scales them down only where the chart is narrower than the layout.</summary>
    public static void PlaceNodes(
        GraphSeriesOption series, IReadOnlyList<GraphPoint> positions, double frameHeightPx, double verticalPaddingPx,
        double leftPx = 0, double rightPx = 0)
    {
        double top = positions.Select(point => Coordinate(point.Y)).DefaultIfEmpty(0).Min();
        double bottom = positions.Select(point => Coordinate(point.Y)).DefaultIfEmpty(FrameHeightUnits).Max();
        // A row has no height to scale by, so ECharts takes it for one a unit taller on each side.
        if (top == bottom)
        {
            top--;
            bottom++;
        }

        double unitPx = frameHeightPx / FrameHeightUnits;
        series.PreserveAspect = "contain";
        series.Left = leftPx;
        series.Right = rightPx;
        series.Top = verticalPaddingPx + top * unitPx;
        series.Bottom = verticalPaddingPx + (FrameHeightUnits - bottom) * unitPx;
    }
}
