using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

public sealed class EngagementStatistics
{
    public long? TotalViews { get; }
    public long? TotalForwards { get; }
    public long TotalReactions { get; }
    public long? TotalComments { get; }

    /// <summary>All custom emoji fold into one flagged entry.</summary>
    public IReadOnlyList<EmojiReactionTotal> ReactionsByEmoji { get; } = [];

    public int CustomEmojiReactions { get; }
    public int PaidStarReactions { get; }

    /// <summary>Skewed low for a grown channel: current subscribers vs old posts.</summary>
    public double? OverallEngagementReachRate { get; }

    public double? WindowedEngagementReachRate { get; }
    public double? EngagementRate { get; }
    public EngagementFunnel? Funnel { get; }
    public double? CommentRate { get; }

    internal EngagementStatistics(
        IReadOnlyList<AlbumPost> posts, int? subscribersCount, StatisticsConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(posts);

        if (posts.Count == 0)
            return;

        int viewFloor = PostMetrics.ViewFloor(configuration);
        int errWindow = Math.Max(1, configuration.ErrWindowPosts);

        var views = new List<int>();
        long forwardsSum = 0;
        int postsWithForwards = 0;
        long commentsSum = 0;
        int postsWithComments = 0;

        foreach (var post in posts)
        {
            if (post.Views is { } v)
                views.Add(v);
            if (post.ForwardsCount is { } f)
            {
                forwardsSum += f;
                postsWithForwards++;
            }
            if (post.CommentsCount is { } c)
            {
                commentsSum += c;
                postsWithComments++;
            }
        }

        TotalViews = views.Count > 0 ? views.Sum(v => (long)v) : null;
        TotalForwards = postsWithForwards > 0 ? forwardsSum : null;
        TotalComments = postsWithComments > 0 ? commentsSum : null;

        (ReactionsByEmoji, TotalReactions, CustomEmojiReactions, PaidStarReactions) = AggregateReactions(posts);

        if (subscribersCount is int subscribers and > 0)
        {
            if (views.Count > 0)
                OverallEngagementReachRate = views.Average() / subscribers;

            WindowedEngagementReachRate = ComputeWindowedReach(posts, errWindow, subscribers);
        }

        (EngagementRate, Funnel, CommentRate) = ComputeRateMetrics(posts, viewFloor);
    }

    private static (IReadOnlyList<EmojiReactionTotal> ByEmoji, long Total, int Custom, int PaidStar)
        AggregateReactions(IReadOnlyList<AlbumPost> posts)
    {
        var byEmoji = posts
            .SelectMany(post => post.Reactions)
            .RankByEmoji()
            .Select(ranked => new EmojiReactionTotal
            {
                Emoji = ranked.Emoji,
                Count = ranked.Count,
                IsCustomEmoji = ranked.IsCustomEmoji,
            })
            .ToList();

        long total = byEmoji.Sum(entry => (long)entry.Count);
        int custom = byEmoji.Where(entry => entry.IsCustomEmoji).Sum(entry => entry.Count);
        int paidStar = byEmoji.Where(entry => entry.Emoji == PostMetrics.PaidStarEmoji).Sum(entry => entry.Count);

        return (byEmoji, total, custom, paidStar);
    }

    private static double? ComputeWindowedReach(IReadOnlyList<AlbumPost> posts, int errWindow, int subscribers)
    {
        var recentViews = posts
            .OrderByDescending(post => post.Representative, MessageOrder.Sent)
            .Take(errWindow)
            .Select(post => post.Views)
            .OfType<int>()
            .ToList();

        return recentViews.Count > 0 ? recentViews.Average() / subscribers : null;
    }

    private static (double? Rate, EngagementFunnel? Funnel, double? CommentRate) ComputeRateMetrics(
        IReadOnlyList<AlbumPost> posts, int viewFloor)
    {
        var eligible = new List<(AlbumPost Post, int Views)>();
        foreach (var post in posts)
        {
            if (PostMetrics.RateViews(post.Views, viewFloor) is { } rateViews)
                eligible.Add((post, rateViews));
        }
        if (eligible.Count == 0)
            return (null, null, null);

        double reactedShare = 0, commentedShare = 0, forwardedShare = 0, engagementRate = 0;
        foreach (var (post, views) in eligible)
        {
            reactedShare += (double)post.ReactionsCount / views;
            commentedShare += (double)(post.CommentsCount ?? 0) / views;
            forwardedShare += (double)(post.ForwardsCount ?? 0) / views;
            engagementRate += PostMetrics.EngagementRate(post, views);
        }

        var funnel = new EngagementFunnel
        {
            ReactedShare = reactedShare / eligible.Count,
            CommentedShare = commentedShare / eligible.Count,
            ForwardedShare = forwardedShare / eligible.Count,
        };

        var commentRates = eligible
            .Select(entry => entry.Post.CommentsCount is { } comments ? (double)comments / entry.Views : (double?)null)
            .OfType<double>()
            .ToList();
        double? commentRate = commentRates.Count > 0 ? commentRates.Average() : null;

        return (engagementRate / eligible.Count, funnel, commentRate);
    }
}

public sealed record EmojiReactionTotal
{
    public required string Emoji { get; init; }
    public required int Count { get; init; }
    public required bool IsCustomEmoji { get; init; }
}

/// <summary>Shares are independent (a viewer can react and forward), so they need not sum to 1.</summary>
public sealed record EngagementFunnel
{
    public required double ReactedShare { get; init; }
    public required double CommentedShare { get; init; }
    public required double ForwardedShare { get; init; }
}
