namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>A line break ends a sentence even without punctuation: people write one thought per line.</summary>
internal static class SentenceSplitter
{
    private static readonly char[] SentenceSeparators = ['.', '!', '?', '\n', '\r'];

    public static List<string> Split(string text) =>
        text.Split(SentenceSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(fragment => fragment.Length >= StatisticsConstants.Writing.MinSentenceLength)
            .ToList();
}
