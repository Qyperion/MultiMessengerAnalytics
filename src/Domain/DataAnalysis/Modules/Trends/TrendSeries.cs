namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary><paramref name="UserId"/> is null for the aggregate; all series' points line up by index.</summary>
public sealed record TrendSeries(string SeriesName, string? UserId, IReadOnlyList<TrendPoint> Points);
