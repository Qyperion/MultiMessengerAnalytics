namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

/// <summary>The rules every channel module rates a post by, so their passes never drift apart.</summary>
internal static class PostMetrics
{
    /// <summary>What the providers write for a paid star (<c>DtoReaction.PaidStarEmoji</c>, out of the analysis' reach);
    /// the subscriber tier cannot tell it from a plain star.</summary>
    public const string PaidStarEmoji = "⭐";

    public static int ViewFloor(StatisticsConfiguration configuration) => Math.Max(1, configuration.MinViewsForRateMetrics);

    /// <summary>Null below the floor, so a handful of views cannot distort a rate.</summary>
    public static int? RateViews(int? views, int viewFloor) => views is { } count && count >= viewFloor ? count : null;

    /// <param name="rateViews">The post's views at or above the floor, as <see cref="RateViews"/> gives them.</param>
    public static double EngagementRate(AlbumPost post, int rateViews) => (double)post.EngagementActions / rateViews;
}
