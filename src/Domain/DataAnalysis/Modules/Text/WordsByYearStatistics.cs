using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public sealed class WordsByYearStatistics
{
    public IReadOnlyList<YearlyWords> ByYear { get; } = [];

    public WordsByYearStatistics(
        MessagesCache cache,
        int topCount = StatisticsConstants.WordsByYear.DefaultTopCount,
        int minWordLength = StatisticsConstants.Words.DefaultMinWordLength)
    {
        ArgumentNullException.ThrowIfNull(cache);
        ByYear = Build(cache.TextFacts, topCount, minWordLength);
    }

    private static IReadOnlyList<YearlyWords> Build(IReadOnlyList<MessageFacts> textFacts, int topCount, int minWordLength)
    {
        if (textFacts.Count == 0)
            return [];

        return textFacts
            .GroupBy(fact => fact.Message.Date.Year)
            .OrderBy(group => group.Key)
            .Select(group => BuildYear(group.Key, group, topCount, minWordLength))
            .ToList();
    }

    private static YearlyWords BuildYear(int year, IEnumerable<MessageFacts> facts, int topCount, int minWordLength)
    {
        var topWords = WordRanking.Rank(WordRanking.CountWords(facts, minWordLength))
            .Select(x => new WordElement(x.Key, x.Value))
            .TakeKeepingCommonWords(topCount);

        var topEmojis = WordRanking.Rank(WordRanking.CountEmojis(facts))
            .Take(topCount)
            .Select(x => new EmojiElement(x.Key, x.Value))
            .ToList();

        return new YearlyWords
        {
            Year = year,
            TopWords = topWords,
            TopEmojis = topEmojis,
        };
    }
}
