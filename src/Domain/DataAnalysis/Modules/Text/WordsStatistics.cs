using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using System.Collections.Frozen;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public sealed class WordsStatistics
{
    public IReadOnlyList<SymbolElement> CharsCounts { get; private set; } = [];

    /// <summary>Ranks by descending count, then by ordinal word order. Keeps the common words among the top,
    /// so either view reaches the same depth.</summary>
    public IReadOnlyList<WordElement> WordsCounts { get; private set; } = [];
    public IReadOnlyList<EmojiElement> EmojisCounts { get; private set; } = [];

    public IReadOnlyList<HashtagElement> HashtagCounts { get; private set; } = [];

    public int TotalHashtagOccurrences { get; private set; }

    /// <summary>Before <see cref="HashtagCounts"/> is truncated.</summary>
    public int DistinctHashtagCount { get; private set; }

    public int TotalEmojiOccurrences { get; private set; }

    /// <summary>Null without a text message.</summary>
    public double? MessagesWithEmojiPercentage { get; private set; }

    private IReadOnlyDictionary<string, int> _allWordCounts = FrozenDictionary<string, int>.Empty;

    public WordsStatistics(MessagesCache cache)
    {
        CalculateStats(cache);
    }

    /// <summary>Any word of the scope's text, also one below the <see cref="WordsCounts"/> cut.</summary>
    public bool Uses(string word) => _allWordCounts.ContainsKey(word);

    /// <inheritdoc cref="Uses"/>
    public int CountOf(string word) => _allWordCounts.GetValueOrDefault(word);

    private void CalculateStats(MessagesCache cache)
    {
        if (cache.MessagesWithText.IsEmpty())
            return;

        _allWordCounts = cache.WordCounts;
        WordsCounts = WordRanking.Rank(cache.WordCounts)
            .Select(x => new WordElement(x.Key, x.Value))
            .TakeKeepingCommonWords(StatisticsConstants.Words.MaxTopItems);

        CountEmojis(cache.TextFacts);
        CountHashtags(cache.TextFacts);
        CharsCounts = CountSymbols(cache.TextFacts);
    }

    private void CountEmojis(IReadOnlyList<MessageFacts> textFacts)
    {
        var emojiCounts = WordRanking.CountEmojis(textFacts);
        var messagesWithEmoji = textFacts.Count(fact => fact.EmojisWithoutLinks.Length > 0);

        TotalEmojiOccurrences = emojiCounts.Values.Sum();
        MessagesWithEmojiPercentage = PercentageShares.Of(messagesWithEmoji, textFacts.Count);

        EmojisCounts = WordRanking.Rank(emojiCounts)
            .Take(StatisticsConstants.Words.MaxTopItems)
            .Select(x => new EmojiElement(x.Key, x.Value))
            .ToList();
    }

    private void CountHashtags(IReadOnlyList<MessageFacts> textFacts)
    {
        var hashtagCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var fact in textFacts)
        {
            foreach (var hashtag in HashtagParser.Parse(fact))
                hashtagCounts.Increment(hashtag);
        }

        TotalHashtagOccurrences = hashtagCounts.Values.Sum();
        DistinctHashtagCount = hashtagCounts.Count;

        HashtagCounts = WordRanking.Rank(hashtagCounts)
            .Take(StatisticsConstants.Words.MaxTopItems)
            .Select(x => new HashtagElement(x.Key, x.Value))
            .ToList();
    }

    // OrderByDescending is stable, so a tie keeps the symbol seen first ahead.
    private static List<SymbolElement> CountSymbols(IReadOnlyList<MessageFacts> textFacts) =>
        TextSymbols.Count(textFacts)
            .OrderByDescending(x => x.Value)
            .Take(StatisticsConstants.Words.MaxTopItems)
            .Select(x => new SymbolElement(x.Key, x.Value))
            .ToList();
}
