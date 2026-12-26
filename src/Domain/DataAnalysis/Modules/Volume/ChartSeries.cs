namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

/// <summary><paramref name="UserId"/> tells apart users sharing a full name; null for the aggregate.</summary>
public record ChartSeries(string SeriesName, string? UserId, IReadOnlyList<ChartPoint> Points);
