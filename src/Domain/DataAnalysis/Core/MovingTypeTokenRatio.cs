namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>
/// Moving-average type-token ratio (Covington &amp; McFall 2010): the share of distinct words in every run of
/// <c>windowWords</c> words in a row, averaged over the text. Unlike distinct ÷ total words it does not fall as the text
/// grows, so a short text and a long one compare fairly.
/// </summary>
internal static class MovingTypeTokenRatio
{
    /// <param name="messageWords">The text's words, message by message in the order they were written; the runs cross
    /// message boundaries.</param>
    /// <returns>0..1, or null for a text shorter than one window.</returns>
    public static double? Of(IReadOnlyList<string[]> messageWords, int windowWords)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowWords);
        if (messageWords.Sum(words => (long)words.Length) < windowWords)
            return null;

        var window = new string[windowWords];
        var countsInWindow = new Dictionary<string, int>(windowWords, StringComparer.Ordinal);
        long seen = 0;
        long distinctSum = 0;

        foreach (var words in messageWords)
        {
            foreach (var word in words)
            {
                int slot = (int)(seen % windowWords);
                if (seen >= windowWords)
                    Forget(countsInWindow, window[slot]);

                window[slot] = word;
                countsInWindow[word] = countsInWindow.GetValueOrDefault(word) + 1;
                seen++;

                if (seen >= windowWords)
                    distinctSum += countsInWindow.Count;
            }
        }

        long windows = seen - windowWords + 1;
        return (double)distinctSum / (windows * windowWords);
    }

    private static void Forget(Dictionary<string, int> countsInWindow, string word)
    {
        int count = countsInWindow[word];
        if (count == 1)
            countsInWindow.Remove(word);
        else
            countsInWindow[word] = count - 1;
    }
}
