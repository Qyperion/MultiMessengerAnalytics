using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

public sealed class CountStatistics
{
    private readonly StatisticsConfiguration _configuration;

    /// <param name="inWritingOrder">False for messages picked in another order, such as the longest first: they get no
    /// <see cref="VocabularyRichness"/>, which reads the words in runs as they were written.</param>
    public CountStatistics(MessagesCache cache, StatisticsConfiguration configuration, bool inWritingOrder = true)
    {
        _configuration = configuration;
        CalculateStats(cache, inWritingOrder);
    }

    public int MessagesCount { get; private set; }
    public int TextMessagesCount { get; private set; }

    public int LinesCount { get; private set; }
    public int WordsCount { get; private set; }
    public long CharsCount { get; private set; }

    /// <summary>Null without a text message, as are the median, the mean, the micro and long percentages and
    /// <see cref="EffortIndex"/>: no text has no length, which a zero would claim.</summary>
    public int? ModeMessageLength { get; private set; }
    public double? MedianMessageLength { get; private set; }
    public double? MeanMessageLength { get; private set; }

    /// <summary>Null without a word, as are the median and the mean.</summary>
    public int? ModeWordLength { get; private set; }
    public int? MedianWordLength { get; private set; }
    public double? MeanWordLength { get; private set; }

    public int VocabularyDiversity { get; private set; }

    /// <summary>The moving-average type-token ratio of the words in writing order, 0..1; null below
    /// <see cref="StatisticsConstants.Vocabulary.RichnessWindowWords"/> words and for messages out of writing order.</summary>
    public double? VocabularyRichness { get; private set; }

    public int ForwardedMessagesCount { get; private set; }

    /// <summary>0..1, unlike the 0..100 percentages here.</summary>
    public double? ForwardedShare => MessagesCount > 0 ? (double)ForwardedMessagesCount / MessagesCount : null;

    public int MicroMessagesCount { get; private set; }
    public double? MicroMessagesPercentage { get; private set; }
    public int LongMessagesCount { get; private set; }
    public double? LongMessagesPercentage { get; private set; }

    public double? EffortIndex { get; private set; }

    private void CalculateStats(MessagesCache cache, bool inWritingOrder)
    {
        MessagesCount = cache.AllMessages.Count;
        ForwardedMessagesCount = cache.AllMessages.Count(message => message.IsForwarded);
        TextMessagesCount = cache.MessagesWithText.Count;

        if (TextMessagesCount == 0)
            return;

        var messagesWithText = cache.MessagesWithText;
        var wordCounts = cache.WordCounts;
        int totalWordsCount = cache.TotalWordsCount;

        WordsCount = totalWordsCount;

        AccumulateMessageLengthStats(messagesWithText);

        var lengths = cache.Lengths;
        ModeMessageLength = lengths.ModeMessageLength;
        MedianMessageLength = lengths.MedianMessageLength;
        ModeWordLength = lengths.ModeWordLength;
        MedianWordLength = lengths.MedianWordLength;
        MeanWordLength = lengths.MeanWordLength;

        VocabularyDiversity = wordCounts.Count;
        if (inWritingOrder)
            VocabularyRichness = MovingTypeTokenRatio.Of(
                [.. cache.TextFacts.Select(fact => fact.Words)], StatisticsConstants.Vocabulary.RichnessWindowWords);
    }

    private void AccumulateMessageLengthStats(IReadOnlyList<Message> messagesWithText)
    {
        int total = messagesWithText.Count;

        long totalChars = 0;
        int lines = 0;
        int micro = 0;
        int longCount = 0;

        foreach (var message in messagesWithText)
        {
            // messagesWithText is the WithText subset, so Text is non-null.
            var text = message.Text!;
            int length = text.Length;

            totalChars += length;

            int newlines = 0;
            foreach (var ch in text)
            {
                if (ch == '\n')
                    newlines++;
            }
            lines += newlines + 1;

            if (_configuration.IsMicro(length))
                micro++;
            if (_configuration.IsLong(length))
                longCount++;
        }

        LinesCount = lines;
        CharsCount = totalChars;
        MicroMessagesCount = micro;
        LongMessagesCount = longCount;
        MicroMessagesPercentage = PercentageShares.Of(micro, total);
        LongMessagesPercentage = PercentageShares.Of(longCount, total);

        double meanMessageLength = (double)totalChars / total;
        MeanMessageLength = meanMessageLength;
        EffortIndex = CalculateEffortIndex(meanMessageLength, (double)longCount / total);
    }

    private static double CalculateEffortIndex(double meanMessageLength, double longFraction)
    {
        double normalizedMean = Math.Min(meanMessageLength / StatisticsConstants.Count.EffortNormalizationDivisor, 1.0);
        return StatisticsConstants.Count.EffortMeanLengthWeight * normalizedMean +
            StatisticsConstants.Count.EffortLongShareWeight * longFraction;
    }
}
