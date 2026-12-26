using BlazorECharts.Options;
using BlazorECharts.Values;

using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>The neutral strokes of an ECharts axis, a new object on every call as each chart's options are.</summary>
public static class EChartAxisStyle
{
    public static AxisLineOption Line() => new() { LineStyle = new LineStyleOption { Color = ChartNeutrals.AxisLine } };

    /// <summary>Leaves ECharts its own choice of drawing them: on a value axis, not on a category axis. An option
    /// assigned null is sent as null, which hides the lines, so this one leaves <c>Show</c> unassigned.</summary>
    public static SplitLineOption SplitLine() =>
        new() { LineStyle = new SplitLineOptionLineStyle { Color = ChartNeutrals.SplitLine } };

    public static SplitLineOption ShownSplitLine(string color) =>
        new() { Show = true, LineStyle = new SplitLineOptionLineStyle { Color = color } };

    /// <summary>ECharts writes a time axis's leading ticks (some years) in bold by default; these stay plain.</summary>
    public static TimeAxisLabelOption TimeLabel() => new()
    {
        Color = ChartNeutrals.AxisLabel,
        Rich = new() { ["primary"] = new TextCommonOption { FontWeight = "normal" } },
    };

    /// <summary>Closer than this the axis would switch from months to days and hours, which monthly and weekly series do not
    /// have.</summary>
    internal static readonly double NarrowestTimeZoomMs = TimeSpan.FromDays(180).TotalMilliseconds;

    /// <summary>A slider under the plot and Ctrl with the wheel over it, both stopping at half a year.</summary>
    public static DataZoomOption?[] TimeZoom() =>
    [
        new SliderDataZoomOption { XAxisIndex = 0, Height = 22, Bottom = 16, ShowDetail = false, MinValueSpan = NarrowestTimeZoomMs },
        new InsideDataZoomOption { XAxisIndex = 0, ZoomOnMouseWheel = "ctrl", MinValueSpan = NarrowestTimeZoomMs },
    ];
}
