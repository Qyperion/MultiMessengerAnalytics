using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

public sealed class PostPerformanceStatistics
{
    // 1-2-5 bands (100, 200, 500, 1K…) spread a channel's typical posts over several of them whatever its reach.
    private const int FirstViewBandStep = 100;
    private static readonly int[] ViewBandStepMantissas = [1, 2, 5];

    public IReadOnlyList<PostProjection> TopByViews { get; } = [];
    public IReadOnlyList<PostProjection> TopByForwards { get; } = [];
    public IReadOnlyList<PostProjection> TopByReactions { get; } = [];
    public IReadOnlyList<PostProjection> TopByComments { get; } = [];
    public IReadOnlyList<PostProjection> TopByVirality { get; } = [];

    /// <summary>Empty bands between the lowest and highest stay, so a gap in the reach still shows.</summary>
    public IReadOnlyList<ViewsDistributionBucket> ViewsDistribution { get; } = [];

    public int PostsWithViews { get; }

    public double? MedianViews { get; }
    public double? MeanViews { get; }

    /// <param name="facts">Of the very messages in <paramref name="albumPosts"/>: looked up by reference.</param>
    internal PostPerformanceStatistics(
        IReadOnlyList<MessageFacts> facts, IReadOnlyList<AlbumPost> albumPosts, StatisticsConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(albumPosts);

        if (facts.Count == 0)
            return;

        int topK = Math.Max(1, configuration.TopPostsCount);
        int viewFloor = PostMetrics.ViewFloor(configuration);

        var posts = BuildProjections(facts, albumPosts, configuration, viewFloor);

        TopByViews = RankBy(posts, projection => projection.Views, topK);
        TopByForwards = RankBy(posts, projection => projection.ForwardsCount, topK);
        TopByReactions = RankBy(posts, projection => projection.ReactionsCount, topK);
        TopByComments = RankBy(posts, projection => projection.CommentsCount, topK);
        TopByVirality = RankByVirality(posts, topK);

        var views = albumPosts.Select(post => post.Views).OfType<int>().ToList();
        PostsWithViews = views.Count;
        if (views.Count > 0)
        {
            MeanViews = views.Average();
            MedianViews = views.Median(count => count);
            ViewsDistribution = BuildViewsDistribution(views);
        }
    }

    private static List<PostProjection> BuildProjections(
        IReadOnlyList<MessageFacts> facts, IReadOnlyList<AlbumPost> posts, StatisticsConfiguration configuration, int viewFloor)
    {
        var factsByMessage = facts
            .ToDictionary<MessageFacts, Message>(fact => fact.Message, ReferenceEqualityComparer.Instance);
        var projections = new List<PostProjection>(posts.Count);

        foreach (var post in posts)
        {
            var message = post.Representative;
            int? views = post.Views;
            int? forwards = post.ForwardsCount;
            double? virality = PostMetrics.RateViews(views, viewFloor) is { } rateViews && forwards is { } f
                ? (double)f / rateViews
                : null;

            projections.Add(new PostProjection
            {
                PostId = message.MessageId,
                Date = message.Date,
                TextPreview = TextPreview.Of(message.Text),
                Category = MessageClassifier.Classify(factsByMessage[message], configuration),
                Views = views,
                ForwardsCount = forwards,
                ReactionsCount = post.ReactionsCount,
                CommentsCount = post.CommentsCount,
                Virality = virality,
            });
        }

        return projections;
    }

    private static IReadOnlyList<PostProjection> RankBy(
        IReadOnlyList<PostProjection> projections, Func<PostProjection, int?> selector, int topK) =>
        projections
            .Select(projection => (Projection: projection, Metric: selector(projection) ?? 0))
            .Where(entry => entry.Metric > 0)
            .OrderByDescending(entry => entry.Metric)
            .ThenBy(entry => entry.Projection.Date)
            .ThenBy(entry => entry.Projection.PostId, StringComparer.Ordinal)
            .Take(topK)
            .Select(entry => entry.Projection)
            .ToList();

    private static IReadOnlyList<PostProjection> RankByVirality(IReadOnlyList<PostProjection> projections, int topK) =>
        projections
            .Where(projection => projection.Virality is > 0)
            .OrderByDescending(projection => projection.Virality ?? 0)
            .ThenBy(projection => projection.Date)
            .ThenBy(projection => projection.PostId, StringComparer.Ordinal)
            .Take(topK)
            .ToList();

    private static IReadOnlyList<ViewsDistributionBucket> BuildViewsDistribution(IReadOnlyList<int> views)
    {
        var bounds = ViewBandBounds(views.Max());
        var counts = new int[bounds.Count - 1];
        foreach (var value in views)
        {
            int index = bounds.BinarySearch(value);
            counts[index >= 0 ? index : ~index - 1]++;
        }

        int lowest = Array.FindIndex(counts, count => count > 0);
        return Enumerable.Range(lowest, counts.Length - lowest)
            .Select(band => new ViewsDistributionBucket
            {
                LowerBound = bounds[band],
                UpperBoundExclusive = bounds[band + 1],
                PostCount = counts[band],
            })
            .ToList();
    }

    private static List<long> ViewBandBounds(int maxViews)
    {
        List<long> bounds = [0];
        for (long step = FirstViewBandStep; ; step *= 10)
        {
            foreach (var mantissa in ViewBandStepMantissas)
            {
                bounds.Add(mantissa * step);
                if (bounds[^1] > maxViews)
                    return bounds;
            }
        }
    }
}

public sealed record ViewsDistributionBucket
{
    public required long LowerBound { get; init; }
    public required long UpperBoundExclusive { get; init; }

    public required int PostCount { get; init; }
}
