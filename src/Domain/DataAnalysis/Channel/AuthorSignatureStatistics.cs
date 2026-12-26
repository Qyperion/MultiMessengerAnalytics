using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

public sealed class AuthorSignatureStatistics
{
    public IReadOnlyList<ChannelAuthor> Authors { get; } = [];

    public IEnumerable<ChannelAuthor> SigningAuthors => Authors.Where(author => !author.IsChannelPseudoAuthor);

    public bool HasSignatures { get; }

    public int SignedPostsCount { get; }

    internal AuthorSignatureStatistics(
        IReadOnlyList<MessageFacts> facts, IReadOnlyList<AlbumPost> albumPosts, StatisticsConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(albumPosts);

        if (facts.Count == 0)
            return;

        int viewFloor = PostMetrics.ViewFloor(configuration);

        var albumPostsByAuthor = albumPosts.ToLookup(post => PostAttribution.Of(post.Representative));
        Authors = facts
            .GroupBy(fact => PostAttribution.Of(fact.Message))
            .Select(group => BuildAuthor(group.Key, [.. group], [.. albumPostsByAuthor[group.Key]], facts.Count, viewFloor, configuration))
            .OrderByDescending(author => author.PostsCount)
            .ThenBy(author => author.Key, StringComparer.Ordinal)
            .ToList();

        HasSignatures = SigningAuthors.Any();
        SignedPostsCount = SigningAuthors.Sum(author => author.PostsCount);
    }

    private static ChannelAuthor BuildAuthor(
        PostAttribution attribution,
        IReadOnlyList<MessageFacts> posts,
        IReadOnlyList<AlbumPost> albumPosts,
        int totalPosts,
        int viewFloor,
        StatisticsConfiguration configuration)
    {
        var views = albumPosts.Select(post => post.Views).OfType<int>().ToList();
        long totalViews = views.Sum(postViews => (long)postViews);

        var rates = albumPosts
            .Select(post => PostMetrics.RateViews(post.Views, viewFloor) is { } views
                ? PostMetrics.EngagementRate(post, views)
                : (double?)null)
            .OfType<double>()
            .ToList();
        double? engagementRate = rates.Count > 0 ? rates.Average() : null;

        return new ChannelAuthor
        {
            Attribution = attribution,
            DisplayName = ResolveDisplayName(attribution, posts),
            PostsCount = posts.Count,
            Share = (double)posts.Count / totalPosts,
            TotalViews = views.Count > 0 ? totalViews : null,
            MeanViews = views.Count > 0 ? (double)totalViews / views.Count : null,
            TotalEngagement = albumPosts.Sum(post => post.EngagementActions),
            EngagementRate = engagementRate,
            FirstPostDate = posts.Min(fact => fact.Message.Date),
            LastPostDate = posts.Max(fact => fact.Message.Date),
            TopCategory = TopCategoryOf(posts, configuration),
        };
    }

    // A peer-keyed author has no user object at the subscriber tier, so fall back to their most frequent signature,
    // else the raw id.
    private static string ResolveDisplayName(PostAttribution attribution, IReadOnlyList<MessageFacts> posts)
    {
        if (attribution.Kind != AttributionKind.Peer)
            return attribution.Key;

        var signedName = posts
            .Where(fact => !string.IsNullOrEmpty(fact.Message.PostAuthor))
            .GroupBy(fact => fact.Message.PostAuthor, StringComparer.Ordinal)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => group.Key)
            .FirstOrDefault();

        return signedName ?? attribution.Key;
    }

    private static MessageCompositionCategory TopCategoryOf(
        IReadOnlyList<MessageFacts> posts, StatisticsConfiguration configuration) =>
        posts
            .GroupBy(fact => MessageClassifier.Classify(fact, configuration))
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key.ToString(), StringComparer.Ordinal)
            .First()
            .Key;
}

public sealed record ChannelAuthor
{
    public required PostAttribution Attribution { get; init; }

    public string Key => Attribution.Key;

    public required string DisplayName { get; init; }

    public bool IsChannelPseudoAuthor => Attribution.Kind == AttributionKind.Unsigned;

    public required int PostsCount { get; init; }

    /// <summary>0..1; author shares sum to 1.</summary>
    public required double Share { get; init; }

    /// <summary>Null when none of the author's posts reports views.</summary>
    public required long? TotalViews { get; init; }

    public required double? MeanViews { get; init; }

    public required long TotalEngagement { get; init; }

    /// <summary>Mean of <c>engagement ÷ views</c> over the author's posts clearing the view floor.</summary>
    public required double? EngagementRate { get; init; }

    public required DateTime FirstPostDate { get; init; }

    public required DateTime LastPostDate { get; init; }

    public required MessageCompositionCategory TopCategory { get; init; }
}
