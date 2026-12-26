using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

internal static class PeriodHighlightsBuilder
{
    private const int MinWordLength = StatisticsConstants.Words.DefaultMinWordLength;
    private const int MinTopUses = StatisticsConstants.Words.MinTopUses;

    public static IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<PeriodHighlight>> Build(
        List<MessageMetrics> facts, TrendDateRange range) =>
        TrendGroupings.Aggregate(
            facts, range,
            fact => fact.Message.Date,
            () => new HighlightAccumulator(),
            (acc, fact) => acc.Add(fact),
            (acc, start) =>
            {
                var topEmoji = acc.TopEmoji();
                return new PeriodHighlight
                {
                    PeriodStart = start,
                    MessagesCount = acc.MessageCount,
                    TopWords = acc.TopWords(),
                    TopEmoji = topEmoji.Key,
                    TopEmojiCount = topEmoji.Count,
                };
            });

    private sealed class HighlightAccumulator
    {
        private readonly Dictionary<string, int> _words = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _emojis = new(StringComparer.Ordinal);

        public int MessageCount { get; private set; }

        public void Add(MessageMetrics fact)
        {
            MessageCount++;
            if (!fact.IsText)
                return;

            WordRanking.AddWords(_words, fact.Words, MinWordLength);
            WordRanking.AddTokens(_emojis, fact.EmojisWithoutLinks);
        }

        public IReadOnlyList<WordElement> TopWords() =>
            WordRanking.Rank(_words.Where(pair => pair.Value >= MinTopUses))
                .Select(pair => new WordElement(pair.Key, pair.Value))
                .TakeKeepingCommonWords(1);

        public (string Key, int Count) TopEmoji() =>
            WordRanking.Rank(_emojis).FirstOrDefault() is { Value: >= MinTopUses } best
                ? (best.Key, best.Value)
                : (string.Empty, 0);
    }
}
