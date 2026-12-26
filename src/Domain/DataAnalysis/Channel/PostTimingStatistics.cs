using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

public sealed class PostTimingStatistics
{
    public IReadOnlyList<HourMetric> ByHour { get; } = [];

    /// <summary>Sunday first.</summary>
    public IReadOnlyList<WeekdayMetric> ByWeekday { get; } = [];

    public IReadOnlyList<MinuteBucket> GapDistribution { get; } = [];

    public PostGap? LongestSilence { get; }

    public TimeSpan? MedianGap { get; }
    public TimeSpan? MeanGap { get; }

    /// <param name="posts">Of the very <paramref name="messages"/>: the means and the gaps take an album once, as its
    /// elements share their counters and come within a second.</param>
    internal PostTimingStatistics(IReadOnlyCollection<Message> messages, IReadOnlyList<AlbumPost> posts)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(posts);

        if (messages.IsEmpty())
            return;

        ByHour = BuildBuckets(messages, posts, HourWeekdayGrid.HourBins, message => message.Date.Hour, (hour, means) => new HourMetric
        {
            Hour = hour,
            PostCount = means.PostCount,
            AveragedPostCount = means.AveragedPostCount,
            MeanViews = means.MeanViews,
        });
        ByWeekday = BuildBuckets(messages, posts, HourWeekdayGrid.WeekdayBins, message => (int)message.Date.DayOfWeek, (day, means) => new WeekdayMetric
        {
            Weekday = (DayOfWeek)day,
            PostCount = means.PostCount,
            AveragedPostCount = means.AveragedPostCount,
            MeanViews = means.MeanViews,
        });

        (GapDistribution, LongestSilence, MedianGap, MeanGap) = BuildCadence([.. posts.Select(post => post.Date).Order()]);
    }

    private static List<TMetric> BuildBuckets<TMetric>(
        IReadOnlyCollection<Message> messages, IReadOnlyList<AlbumPost> posts, int bucketCount, Func<Message, int> keyOf,
        Func<int, BucketMeans, TMetric> metric)
    {
        var postCount = new int[bucketCount];
        var averagedPostCount = new int[bucketCount];
        var viewsSum = new long[bucketCount];
        var viewsCount = new int[bucketCount];

        foreach (var message in messages)
            postCount[keyOf(message)]++;

        foreach (var post in posts)
        {
            int key = keyOf(post.Representative);
            averagedPostCount[key]++;
            if (post.Views is { } v)
            {
                viewsSum[key] += v;
                viewsCount[key]++;
            }
        }

        var result = new List<TMetric>(bucketCount);
        for (int key = 0; key < bucketCount; key++)
            result.Add(metric(key, new BucketMeans(postCount[key], averagedPostCount[key], Mean(viewsSum[key], viewsCount[key]))));

        return result;
    }

    private readonly record struct BucketMeans(int PostCount, int AveragedPostCount, double? MeanViews);

    private static (IReadOnlyList<MinuteBucket> Distribution, PostGap? Longest, TimeSpan? Median, TimeSpan? Mean)
        BuildCadence(IReadOnlyList<DateTime> postDates)
    {
        if (postDates.Count < 2)
            return ([], null, null, null);

        var gaps = new List<TimeSpan>(postDates.Count - 1);
        PostGap? longest = null;

        for (int i = 1; i < postDates.Count; i++)
        {
            var gap = postDates[i] - postDates[i - 1];
            gaps.Add(gap);

            if (longest is null || gap > longest.Duration)
                longest = new PostGap { Start = postDates[i - 1], End = postDates[i], Duration = gap };
        }

        var distribution = MinuteHistogram.Count(gaps.Select(gap => gap.TotalMinutes), StatisticsConstants.Channel.PostGapBuckets);

        return (distribution, longest, gaps.Median(gap => gap), MeanOf(gaps));
    }

    private static double? Mean(long sum, int count) => count > 0 ? (double)sum / count : null;

    private static TimeSpan MeanOf(List<TimeSpan> gaps) =>
        new((long)gaps.Average(gap => gap.Ticks));
}

public sealed record HourMetric
{
    public required int Hour { get; init; }
    public required int PostCount { get; init; }

    /// <summary>An album once: what the means rest on.</summary>
    public required int AveragedPostCount { get; init; }

    public required double? MeanViews { get; init; }
}

public sealed record WeekdayMetric
{
    public required DayOfWeek Weekday { get; init; }
    public required int PostCount { get; init; }

    /// <inheritdoc cref="HourMetric.AveragedPostCount"/>
    public required int AveragedPostCount { get; init; }

    public required double? MeanViews { get; init; }
}

public sealed record PostGap
{
    public required DateTime Start { get; init; }
    public required DateTime End { get; init; }
    public required TimeSpan Duration { get; init; }
}
