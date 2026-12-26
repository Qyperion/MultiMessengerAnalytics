namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary>Series of one grouping share the period axis, so points line up index-for-index.</summary>
public sealed record InfluenceTrendSeries(string UserId, string Name, IReadOnlyList<InfluenceTrendPoint> Points);
