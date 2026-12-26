using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

/// <summary>Not a fork of <see cref="TrendStatistics"/>: its turn-taking products mean nothing for one author. A post's
/// counters go to its publish period, as arrival times do not exist at the subscriber tier.</summary>
public sealed class ChannelTrendStatistics
{
    public IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<ChannelTrendPoint>> Summaries { get; }

    public IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<CompositionPeriod>> Composition { get; }

    /// <param name="facts">Of the very messages in <paramref name="posts"/>: looked up by reference.</param>
    internal ChannelTrendStatistics(
        IReadOnlyList<MessageFacts> facts, IReadOnlyList<AlbumPost> posts, int? subscribersCount, StatisticsConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(posts);

        if (facts.Count == 0)
        {
            Summaries = TrendGroupings.BuildAll<ChannelTrendPoint>(_ => []);
            Composition = TrendGroupings.BuildAll<CompositionPeriod>(_ => []);
            return;
        }

        int viewFloor = PostMetrics.ViewFloor(configuration);
        int? subscribers = subscribersCount is > 0 ? subscribersCount : null;

        // Both products share one range, so their period axes line up index for index.
        var range = new TrendDateRange(facts.Min(fact => fact.Message.Date), facts.Max(fact => fact.Message.Date));

        // An album's counters go once, to the period of its first element.
        var postsByFirstElement = posts.ToDictionary<AlbumPost, Message>(post => post.Elements[0], ReferenceEqualityComparer.Instance);

        Summaries = TrendGroupings.Aggregate(
            facts, range,
            fact => fact.Message.Date,
            () => new PeriodAccumulator(viewFloor),
            (accumulator, fact) => accumulator.Add(fact, postsByFirstElement.GetValueOrDefault(fact.Message)),
            (accumulator, start) => accumulator.ToPoint(start, subscribers));
        Composition = CompositionBuilder.Build(
            facts, range, fact => fact.Message.Date, fact => MessageClassifier.Classify(fact, configuration));
    }

    private sealed class PeriodAccumulator(int viewFloor)
    {
        private int _posts;
        private int _postsWithViews;
        private long _viewsSum;
        private long _engagementSum;
        private int _edited;
        private int _textPosts;
        private long _textLengthSum;
        private int _eligiblePosts;
        private double _engagementRateSum;

        public void Add(MessageFacts fact, AlbumPost? startedPost)
        {
            _posts++;

            if (fact.Message.EditDate.HasValue)
                _edited++;

            if (fact.IsText)
            {
                _textPosts++;
                _textLengthSum += fact.TextLength;
            }

            if (startedPost is not null)
                AddCounters(startedPost);
        }

        private void AddCounters(AlbumPost post)
        {
            _engagementSum += post.EngagementActions;

            if (post.Views is { } views)
            {
                _postsWithViews++;
                _viewsSum += views;

                if (PostMetrics.RateViews(views, viewFloor) is { } rateViews)
                {
                    _eligiblePosts++;
                    _engagementRateSum += PostMetrics.EngagementRate(post, rateViews);
                }
            }
        }

        public ChannelTrendPoint ToPoint(DateTime periodStart, int? subscribers)
        {
            double? meanViews = _postsWithViews > 0 ? (double)_viewsSum / _postsWithViews : null;

            return new ChannelTrendPoint
            {
                PeriodStart = periodStart,
                PostsCount = _posts,
                TotalViews = _postsWithViews > 0 ? _viewsSum : null,
                MeanViews = meanViews,
                TotalEngagement = _engagementSum,
                EngagementRate = _eligiblePosts > 0 ? _engagementRateSum / _eligiblePosts : null,
                EngagementReachRate = subscribers is { } subs && meanViews is { } mean ? mean / subs : null,
                EditedShare = _posts > 0 ? (double)_edited / _posts : null,
                MeanPostLength = _textPosts > 0 ? (double)_textLengthSum / _textPosts : null,
            };
        }
    }
}

/// <summary>A rate or mean is null over an empty denominator, so it never plots as a misleading zero.</summary>
public sealed record ChannelTrendPoint
{
    public required DateTime PeriodStart { get; init; }

    public int PostsCount { get; init; }

    /// <summary>Null when no post in the period reports views.</summary>
    public long? TotalViews { get; init; }

    public double? MeanViews { get; init; }

    public long TotalEngagement { get; init; }

    /// <summary>Mean of <c>engagement ÷ views</c> over posts clearing the view floor.</summary>
    public double? EngagementRate { get; init; }

    /// <summary>Divides by the current subscriber count, so early periods of a grown channel read low.</summary>
    public double? EngagementReachRate { get; init; }

    /// <summary>0..1.</summary>
    public double? EditedShare { get; init; }

    /// <summary>In characters, over text posts.</summary>
    public double? MeanPostLength { get; init; }
}
