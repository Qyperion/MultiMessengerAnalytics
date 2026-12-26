using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

/// <summary>Every word and emoji ranking goes through here, so one token leads wherever it is ranked.</summary>
public static class WordRanking
{
    internal static Dictionary<string, int> CountWords(IEnumerable<MessageFacts> facts, int minWordLength)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var fact in facts)
            AddWords(counts, fact.Words, minWordLength);
        return counts;
    }

    internal static Dictionary<string, int> CountEmojis(IEnumerable<MessageFacts> facts)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var fact in facts)
            AddTokens(counts, fact.EmojisWithoutLinks);
        return counts;
    }

    internal static void AddWords(Dictionary<string, int> counts, ReadOnlySpan<string> words, int minWordLength)
    {
        foreach (var word in words)
        {
            if (word.Length >= minWordLength)
                counts.Increment(word);
        }
    }

    internal static void AddTokens(Dictionary<string, int> counts, ReadOnlySpan<string> tokens)
    {
        foreach (var token in tokens)
            counts.Increment(token);
    }

    public static IOrderedEnumerable<KeyValuePair<string, int>> Rank(IEnumerable<KeyValuePair<string, int>> counts) =>
        counts
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key, StringComparer.Ordinal);
}
