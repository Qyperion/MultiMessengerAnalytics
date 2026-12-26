using MultiMessengerAnalytics.Application.Charting;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public enum TrendDirection
{
    Up,
    Down,
    Flat,
}

public sealed record NamedTrendSeries(string Name, string Color, IReadOnlyList<TrendChartPoint> Points);

public sealed record HeatmapCell(string Column, decimal Value);

public sealed record HeatmapRowSeries(string Row, IReadOnlyList<HeatmapCell> Cells);

public sealed record TrendSummaryRow
{
    public required string Metric { get; init; }
    public required string FirstText { get; init; }
    public required string LastText { get; init; }
    public required TrendDirection Direction { get; init; }

    /// <summary>How far the value moved: in percent of the first one, a share in percentage points.</summary>
    public required string Change { get; init; }

    public string? Hint { get; init; }
}
