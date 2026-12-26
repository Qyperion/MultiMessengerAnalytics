using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

public sealed class ReplyStatistics
{
    public int TotalReplies { get; private set; }
    public int TotalMessages { get; private set; }
    public double ReplyPercentage { get; private set; }

    public double? AverageResponseTimeMinutes { get; private set; }

    public double? MedianResponseTimeMinutes { get; private set; }

    public double? FastestResponseTimeMinutes { get; private set; }

    public double? SlowestResponseTimeMinutes { get; private set; }

    public int NonReplyMessagesCount { get; private set; }

    /// <summary>Whole-corpus only (a chain spans authors): null in a participant's slice and without a chain, as is the
    /// maximum. Replies may have none: their originals can lie outside the messages counted.</summary>
    public double? AverageReplyChainLength { get; private set; }

    public int? MaxReplyChainLength { get; private set; }

    public IReadOnlyList<MinuteBucket> ResponseTimeBuckets { get; private set; } = [];

    /// <summary>Inside the pipeline the whole-dialog aggregate reuses the dialog's reply graph instead.</summary>
    public ReplyStatistics(IReadOnlyCollection<Message> messages)
        : this(new ReplyGraph(messages as IReadOnlyList<Message> ?? [.. messages]), messages)
    {
    }

    /// <param name="counted">The scope's own messages: the dialog's graph also holds its service lines, which count as
    /// no message and no reply.</param>
    internal ReplyStatistics(ReplyGraph replies, IReadOnlyCollection<Message> counted)
    {
        CountReplies(counted);
        SummarizeResponseTimes(replies.Pairs.Select(pair => pair.ResponseTimeMinutes).ToList());
        SummarizeThreads(replies.Threads);
    }

    private ReplyStatistics()
    {
    }

    /// <summary>Response times come from dialog-wide pairs: the slice alone pairs only replies to oneself.</summary>
    internal static ReplyStatistics ForParticipant(
        IReadOnlyCollection<Message> participantMessages, IReadOnlyCollection<double> responseTimesMinutes)
    {
        var statistics = new ReplyStatistics();
        statistics.CountReplies(participantMessages);
        statistics.SummarizeResponseTimes(responseTimesMinutes);
        return statistics;
    }

    private void CountReplies(IReadOnlyCollection<Message> messages)
    {
        TotalMessages = messages.Count;

        TotalReplies = messages.Count(m => !string.IsNullOrEmpty(m.ReplyToMessageId));
        ReplyPercentage = PercentageShares.Of(TotalReplies, TotalMessages);
        NonReplyMessagesCount = TotalMessages - TotalReplies;
    }

    private void SummarizeResponseTimes(IReadOnlyCollection<double> responseTimesMinutes)
    {
        if (responseTimesMinutes.Count == 0)
            return;

        AverageResponseTimeMinutes = responseTimesMinutes.Average();
        FastestResponseTimeMinutes = responseTimesMinutes.Min();
        SlowestResponseTimeMinutes = responseTimesMinutes.Max();

        MedianResponseTimeMinutes = responseTimesMinutes.Median(x => x);
        ResponseTimeBuckets = MinuteHistogram.Count(responseTimesMinutes, StatisticsConstants.Replies.TimeBuckets);
    }

    private void SummarizeThreads(IReadOnlyList<ReplyThread> threads)
    {
        if (threads.Count == 0)
            return;

        AverageReplyChainLength = threads.Average(thread => thread.MessageIds.Count);
        MaxReplyChainLength = threads.Max(thread => thread.MessageIds.Count);
    }
}
