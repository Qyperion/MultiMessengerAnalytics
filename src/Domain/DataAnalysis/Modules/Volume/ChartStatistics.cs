using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;
using System.Runtime.CompilerServices;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

public sealed class ChartStatistics
{
    public const string AllSeriesName = "All";

    /// <summary>The ranges of the message length charts, point by point: their labels are only names.</summary>
    public IReadOnlyList<MessageLengthRange> MessageLengthRanges { get; } = [];

    public IReadOnlyList<ChartSeries>? MessagesLengthDistributionByCountChart { get; }
    public IReadOnlyList<ChartSeries>? MessagesLengthDistributionByPercentChart { get; }
    public IReadOnlyList<ChartSeries>? WordsLengthDistributionByCountChart { get; }
    public IReadOnlyList<ChartSeries>? WordsLengthDistributionByPercentChart { get; }
    public IReadOnlyList<Dictionary<ActivityChartGrouping, ActivitySeries>>? ActivityByMessagesChart { get; }
    public IReadOnlyList<Dictionary<ActivityChartGrouping, ActivitySeries>>? ActivityByCharsChart { get; }

    public ChartStatistics(DialogAnalysisContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var scopes = context.UserScopes;
        var dayBoundary = context.Configuration.DayBoundary;
        var aggregate = context.AggregateScope;
        if (aggregate.Facts.Count == 0)
            return;

        ActivityByMessagesChart = GenerateActivityByMessagesChart(scopes, dayBoundary);

        if (aggregate.TextFacts.Count == 0)
            return;

        MessageLengthRanges = MessageLengthBuckets.EqualFrequencyRanges(aggregate.Lengths.MessagesByLength());
        (MessagesLengthDistributionByCountChart, MessagesLengthDistributionByPercentChart) =
            GetMessagesLengthDistributionCharts(scopes, MessageLengthRanges);
        (WordsLengthDistributionByCountChart, WordsLengthDistributionByPercentChart) =
            GetWordsLengthDistributionCharts(scopes);
        ActivityByCharsChart = GetActivityByCharsChart(scopes, dayBoundary);
    }

    private static (List<ChartSeries> ByCount, List<ChartSeries> ByPercent) GetMessagesLengthDistributionCharts(
        IReadOnlyList<UserScope> scopes, IReadOnlyList<MessageLengthRange> categories)
    {
        return GetDistributionCharts(
            scopes, scopes.Select(scope => GetMessageLengthBuckets(scope.Lengths, categories)).ToList());
    }

    // Every series spans lengths 1..longest in the chat, so an unused length is a zero, not a gap the category axis
    // would close up.
    private static (List<ChartSeries> ByCount, List<ChartSeries> ByPercent) GetWordsLengthDistributionCharts(
        IReadOnlyList<UserScope> scopes)
    {
        int longestShownLength = scopes[0].Lengths.WordLengths.Keys
            .Where(length => length < WordLengthsShownBelow)
            .DefaultIfEmpty(0)
            .Max();
        return GetDistributionCharts(
            scopes, scopes.Select(scope => GetWordLengthBuckets(scope.Lengths, longestShownLength)).ToList());
    }

    private static (List<ChartSeries> ByCount, List<ChartSeries> ByPercent) GetDistributionCharts(
        IReadOnlyList<UserScope> scopes, IReadOnlyList<List<DistributionBucket>> bucketsByScope)
    {
        var buckets = BuildBuckets(scopes, scope => scope.TextFacts);
        return (ToSeries(asPercent: false), ToSeries(asPercent: true));

        List<ChartSeries> ToSeries(bool asPercent) => buckets
            .Select((bucket, index) => new ChartSeries(
                bucket.SeriesName,
                bucket.UserId,
                bucketsByScope[index]
                    .Select(b => new ChartPoint
                    {
                        X = b.Label,
                        Y = b.GetValue(asPercent),
                    })
                    .ToList()))
            .ToList();
    }

    private static List<DistributionBucket> GetMessageLengthBuckets(
        LengthHistograms lengths,
        IReadOnlyList<MessageLengthRange> categories)
    {
        var lengthPrefix = BuildMessageLengthPrefix(lengths.MessagesByLength());

        return categories
            .Select(range => new DistributionBucket(
                range.Label, CountMessageLengthsInRange(lengthPrefix, range.From, range.To), lengths.MessagesCount))
            .ToList();
    }

    private const int WordLengthsShownBelow = 20;

    private static List<DistributionBucket> GetWordLengthBuckets(LengthHistograms lengths, int longestShownLength)
    {
        return Enumerable.Range(1, longestShownLength)
            .Select(length => new DistributionBucket(
                length.ToString(CultureInfo.InvariantCulture),
                lengths.WordLengths.GetValueOrDefault(length),
                lengths.WordsCount))
            .ToList();
    }

    private readonly record struct DistributionBucket(string Label, int Count, int Total)
    {
        // Rounded per bucket, so a percent series need not sum to exactly 100.
        public decimal GetValue(bool asPercent)
        {
            if (!asPercent)
                return Count;

            return Total > 0 ? Math.Round(100m * Count / Total, 2, MidpointRounding.ToEven) : 0m;
        }
    }

    private static List<Dictionary<ActivityChartGrouping, ActivitySeries>> GenerateActivityByMessagesChart(
        IReadOnlyList<UserScope> scopes, DayBoundary dayBoundary)
    {
        return BuildActivityChart(scopes, scope => scope.Facts, _ => 1, dayBoundary);
    }

    private static List<Dictionary<ActivityChartGrouping, ActivitySeries>> GetActivityByCharsChart(
        IReadOnlyList<UserScope> scopes, DayBoundary dayBoundary)
    {
        return BuildActivityChart(scopes, scope => scope.TextFacts, message => message.Text?.Length ?? 0, dayBoundary);
    }

    private static List<Dictionary<ActivityChartGrouping, ActivitySeries>> BuildActivityChart(
        IReadOnlyList<UserScope> scopes,
        Func<UserScope, IReadOnlyList<MessageFacts>> factsSelector,
        Func<Message, decimal> valueSelector,
        DayBoundary dayBoundary)
    {
        // The axis spans every message whatever the selector keeps, so Messages and Characters share it point for point.
        var allFacts = scopes[0].Facts;
        var firstDate = allFacts[0].Message.Date;
        var lastDate = allFacts[^1].Message.Date;

        var result = new List<Dictionary<ActivityChartGrouping, ActivitySeries>>();
        foreach (var bucket in BuildBuckets(scopes, factsSelector))
        {
            var messages = bucket.Facts.Select(fact => fact.Message).ToList();
            var dictionary = Enum.GetValues<ActivityChartGrouping>()
                .ToDictionary(chartGrouping => chartGrouping,
                    chartGrouping => new ActivitySeries(bucket.SeriesName, bucket.UserId,
                        GetActivityPoints(chartGrouping, messages, firstDate, lastDate, valueSelector, dayBoundary)));

            result.Add(dictionary);
        }

        return result;
    }

    private readonly record struct FactBucket(string? UserId, string SeriesName, IReadOnlyList<MessageFacts> Facts);

    private static List<FactBucket> BuildBuckets(
        IReadOnlyList<UserScope> scopes, Func<UserScope, IReadOnlyList<MessageFacts>> factsSelector)
    {
        var buckets = new List<FactBucket>(scopes.Count);
        foreach (var scope in scopes)
            buckets.Add(new FactBucket(scope.User?.Id, scope.User?.FullName ?? AllSeriesName, factsSelector(scope)));
        return buckets;
    }

    private static int[] BuildMessageLengthPrefix(int[] lengthHistogram)
    {
        if (lengthHistogram.Length == 0)
            return [];

        var prefix = new int[lengthHistogram.Length + 1];
        for (int i = 0; i < lengthHistogram.Length; i++)
            prefix[i + 1] = prefix[i] + lengthHistogram[i];

        return prefix;
    }

    private static int CountMessageLengthsInRange(int[] lengthPrefix, int bottomBound, int upperBound)
    {
        if (lengthPrefix.Length == 0)
            return 0;

        int maxMessageLength = lengthPrefix.Length - 2;
        if (bottomBound > upperBound || upperBound < 0 || bottomBound > maxMessageLength)
            return 0;

        int start = Math.Max(bottomBound, 0);
        int end = Math.Min(upperBound, maxMessageLength);
        return lengthPrefix[end + 1] - lengthPrefix[start];
    }

    private static IReadOnlyList<ActivityPoint> GetActivityPoints(
        ActivityChartGrouping grouping,
        IReadOnlyList<Message> messages,
        DateTime firstDate,
        DateTime lastDate,
        Func<Message, decimal> valueSelector,
        DayBoundary dayBoundary) =>
        PeriodBucketer.Aggregate(
            firstDate, lastDate, ActivityPeriods.ToPeriod(grouping), messages,
            message => message.Date,
            () => new StrongBox<decimal>(),
            (sum, message) => sum.Value += valueSelector(message),
            (sum, start) => new ActivityPoint(start, sum.Value),
            dayBoundary);
}
