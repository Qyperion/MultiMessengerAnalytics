using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Models.Global;

public sealed record GlobalScopeView(string Key, string Name, GlobalScope Scope);

public sealed record AggregateTokenCount(string Token, int Count);

public sealed record AggregateMediaBucket(MediaType Type, int Count)
{
    public string Name => MediaTypeLabels.Plural(Type);
}

public sealed record DistributionPoint(string Label, int Count, double Percent);

public sealed class GlobalAggregatesView(GlobalAnalysisResult result, DialogKind scope)
{
    public const string MeKey = "me";
    public const string PartnersKey = "partners";
    public const string AllKey = "all";

    public IReadOnlyList<GlobalScopeView> Scopes { get; } =
    [
        new(MeKey, GlobalScopeNames.Me, result.Me),
        new(PartnersKey, GlobalScopeNames.Others(scope), result.Partners),
        new(AllKey, GlobalScopeNames.All, result.All),
    ];

    public GlobalScopeView ScopeByKey(string key) =>
        Scopes.FirstOrDefault(scope => scope.Key == key) ?? Scopes[^1];

    public static bool HasMessages(GlobalScope scope) => scope.MessagesCount > 0;

    /// <summary>Where a group's "×" sets me against the average other member.</summary>
    public IReadOnlyList<ChatComparisonRow> ComparedChats { get; } = AverageMember.ComparedChats(result);

    /// <summary>Cut once from the whole corpus, so the three scopes plot against the same ranges.</summary>
    public IReadOnlyList<MessageLengthRange> MessageLengthRanges { get; } =
        MessageLengthBuckets.EqualFrequencyRanges(CountsByLength(result.All.MessageLengthHistogram));

    public IReadOnlyList<DistributionPoint> MessageLengthDistribution(GlobalScope scope)
    {
        long total = Total(scope.MessageLengthHistogram);
        if (total == 0)
            return [];

        var countsByLength = CountsByLength(scope.MessageLengthHistogram);
        return MessageLengthRanges
            .Select(range =>
            {
                int count = 0;
                for (int length = range.From; length <= Math.Min(range.To, countsByLength.Length - 1); length++)
                    count += countsByLength[length];
                return new DistributionPoint(NumberFormat.IntegerRange(range.From, range.To), count, 100.0 * count / total);
            })
            .ToList();
    }

    private readonly int _longestWordLength = result.All.WordLengthHistogram
        .Where(entry => entry.Value > 0)
        .Select(entry => entry.Key)
        .DefaultIfEmpty(0)
        .Max();

    /// <summary>Runs to the whole corpus's longest word, so the three scopes share one category axis.</summary>
    public IReadOnlyList<DistributionPoint> WordLengthDistribution(GlobalScope scope)
    {
        long total = Total(scope.WordLengthHistogram);
        if (total == 0)
            return [];

        return Enumerable.Range(1, _longestWordLength)
            .Select(length =>
            {
                int count = scope.WordLengthHistogram.GetValueOrDefault(length);
                return new DistributionPoint(length.ToString(CultureInfo.InvariantCulture), count, 100.0 * count / total);
            })
            .ToList();
    }

    private static long Total(IReadOnlyDictionary<int, int> histogram)
    {
        long total = 0;
        foreach (var count in histogram.Values)
            total += count;
        return total;
    }

    private static int[] CountsByLength(IReadOnlyDictionary<int, int> histogram)
    {
        if (histogram.Count == 0)
            return [];

        var counts = new int[histogram.Keys.Max() + 1];
        foreach (var (length, count) in histogram)
            counts[length] = count;
        return counts;
    }

    public static IReadOnlyList<AggregateTokenCount> TopWords(
        GlobalScope scope, CommonWords commonWords, int take, int minLength = 1, bool showCommonWords = true) =>
        TopTokens(scope.WordCounts
            .Where(entry => entry.Key.Length >= minLength)
            .WhereShown(showCommonWords, commonWords, entry => entry.Key), take);

    public static IReadOnlyList<AggregateTokenCount> TopEmoji(GlobalScope scope, int take) =>
        TopTokens(scope.EmojiCounts, take);

    public static IReadOnlyList<AggregateTokenCount> TopReactions(GlobalScope scope, int take) =>
        TopTokens(FoldCustomEmoji(scope.ReactionCounts), take);

    // Persisted summaries lose the custom-emoji flag, so a custom emoji is told by its token: digits alone.
    private static Dictionary<string, int> FoldCustomEmoji(IReadOnlyDictionary<string, int> counts)
    {
        var folded = new Dictionary<string, int>(counts.Count, StringComparer.Ordinal);
        foreach (var (token, count) in counts)
        {
            var key = IsCustomEmojiId(token) ? ReactionLabel.CustomEmojiGlyph : token;
            folded[key] = folded.GetValueOrDefault(key) + count;
        }

        return folded;
    }

    private static bool IsCustomEmojiId(string token) => token.Length > 0 && token.All(char.IsAsciiDigit);

    private static IReadOnlyList<AggregateTokenCount> TopTokens(IEnumerable<KeyValuePair<string, int>> counts, int take) =>
        WordRanking.Rank(counts)
            .Take(take)
            .Select(entry => new AggregateTokenCount(entry.Key, entry.Value))
            .ToList();

    public static IReadOnlyList<AggregateMediaBucket> MediaBuckets(GlobalScope scope) =>
        MediaTypeCounters.Order
            .Select(type => new AggregateMediaBucket(type, scope.CountOf(type)))
            .Where(bucket => bucket.Count > 0)
            .OrderByDescending(bucket => bucket.Count)
            .ToList();

    /// <summary>The buckets <see cref="ChatSummaryTotals.TotalMediaCount"/> adds up.</summary>
    public static IReadOnlyList<AggregateMediaBucket> MediaFileBuckets(GlobalScope scope) =>
        MediaBuckets(scope).Where(bucket => MediaTypeCounters.IsFile(bucket.Type)).ToList();
}
