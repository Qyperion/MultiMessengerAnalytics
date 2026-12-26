namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>
/// The heights, in pixels, of the charts drawn at a fixed height: one per role of the chart on its page, so charts of
/// the same role match across tabs and charts side by side make an even row. A chart that grows with its rows is sized
/// by its own rule.
/// </summary>
public static class ChartHeights
{
    /// <summary>A strip: one row of a heatmap, or a small chart stacked under another in the same card.</summary>
    public const int Strip = 260;

    /// <summary>A chart in half the width, beside another chart or a table; a pie beside a chart takes the row's
    /// height too.</summary>
    public const int Half = 300;

    public const int FullWidth = 360;

    /// <summary>A pie or a donut with its legend.</summary>
    public const int Pie = 380;

    /// <summary>A radar or a polar chart, whose labels go round the whole circle.</summary>
    public const int Radar = 420;
}
