using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>Text messages by their length in characters, and words by theirs, a repeated word counted each time it was
/// written. Both histograms keep the order in which a length first appeared, which the modes' tie-break reads.</summary>
public sealed class LengthHistograms
{
    public IReadOnlyDictionary<int, int> MessageLengths { get; }
    public int MessagesCount { get; }
    public IReadOnlyDictionary<int, int> WordLengths { get; }
    public int WordsCount { get; }

    /// <param name="messagesCount">The text messages the medians split, which may be counted apart from the
    /// histogram.</param>
    internal LengthHistograms(
        IReadOnlyDictionary<int, int> messageLengths, int messagesCount, IReadOnlyDictionary<int, int> wordLengths, int wordsCount)
    {
        MessageLengths = messageLengths;
        MessagesCount = messagesCount;
        WordLengths = wordLengths;
        WordsCount = wordsCount;
    }

    internal static LengthHistograms Of(IReadOnlyList<MessageFacts> textFacts)
    {
        var messageLengths = new Dictionary<int, int>();
        var wordLengths = new Dictionary<int, int>();
        int wordsCount = 0;
        foreach (var fact in textFacts)
        {
            messageLengths.Increment(fact.TextLength);
            foreach (var word in fact.Words)
                wordLengths.Increment(word.Length);
            wordsCount += fact.Words.Length;
        }
        return new LengthHistograms(messageLengths, textFacts.Count, wordLengths, wordsCount);
    }

    /// <summary>Null without a text message, as is the median.</summary>
    public int? ModeMessageLength => MessagesCount > 0 ? HistogramStatistics.Mode(MessageLengths) : null;

    public double? MedianMessageLength => MessagesCount > 0 ? HistogramStatistics.Median(MessageLengths, MessagesCount) : null;

    /// <summary>Null without a word, as are the median and the mean.</summary>
    public int? ModeWordLength => WordsCount > 0 ? HistogramStatistics.Mode(WordLengths) : null;

    public int? MedianWordLength => WordsCount > 0 ? HistogramStatistics.UpperMedian(WordLengths, WordsCount) : null;

    public double? MeanWordLength => WordsCount > 0 ? (double)WordLengths.Sum(entry => (long)entry.Key * entry.Value) / WordsCount : null;

    /// <summary>Indexed by length, so the index runs to the longest message.</summary>
    internal int[] MessagesByLength()
    {
        if (MessageLengths.Count == 0)
            return [];

        var counts = new int[MessageLengths.Keys.Max() + 1];
        foreach (var (length, count) in MessageLengths)
            counts[length] = count;
        return counts;
    }
}
