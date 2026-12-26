namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

public sealed record ActivityPoint(DateTime PeriodStart, decimal Value);

public sealed record ActivitySeries(string SeriesName, string? UserId, IReadOnlyList<ActivityPoint> Points);
