using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>Language mixes and latency medians do not merge; they stay per-chat comparison columns.</summary>
public sealed record GlobalScope : ChatSummaryTotals
{
    /// <summary>Null without a text message.</summary>
    public double? MedianMessageLength { get; init; }
    public int VocabularyDiversity { get; init; }

    public GlobalScope()
    {
    }

    private GlobalScope(IReadOnlyList<ChatSummarySide> sides)
        : base(sides)
    {
        MedianMessageLength = TextMessagesCount > 0 ? HistogramStatistics.Median(MessageLengthHistogram, TextMessagesCount) : null;
        VocabularyDiversity = WordCounts.Count;
    }

    public static GlobalScope FromSides(IReadOnlyList<ChatSummarySide> sides) => new(sides);
}
