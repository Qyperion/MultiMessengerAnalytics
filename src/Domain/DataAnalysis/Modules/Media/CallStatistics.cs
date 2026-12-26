using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

public sealed class CallStatistics
{
    public int TotalCallsCount { get; private set; }

    public int AudioCallsCount { get; private set; }

    public int VideoCallsCount { get; private set; }

    public long TotalDurationSeconds { get; private set; }

    public long AudioCallsDurationSeconds { get; private set; }

    public long VideoCallsDurationSeconds { get; private set; }

    /// <summary>Null without a call among the <see cref="TimedCallsCount"/>, as are the longest and the shortest: no call
    /// has no length, which a zero would claim.</summary>
    public double? AverageCallDurationSeconds { get; private set; }

    public int? LongestCallDurationSeconds { get; private set; }

    public int? ShortestCallDurationSeconds { get; private set; }

    public int CompletedCallsCount { get; private set; }

    /// <summary>Completed calls whose length the source keeps: the average, the longest, the shortest and the
    /// distribution stand on these alone.</summary>
    public int TimedCallsCount { get; private set; }

    /// <summary>Calls were answered, yet the source kept the length of none: a total duration is unknown, not zero.</summary>
    public bool DurationsUnknown => CompletedCallsCount > 0 && TimedCallsCount == 0;

    public int MissedCallsCount { get; private set; }

    /// <summary>Always zero for reason-less data, which cannot tell a decline from a miss.</summary>
    public int DeclinedCallsCount { get; private set; }

    /// <summary>0..1 of all call attempts; null without one.</summary>
    public double? MissedCallRate { get; private set; }

    /// <summary>Every bucket, zeros included even without a call, so per-caller series line up.</summary>
    public IReadOnlyList<MinuteBucket> DurationBuckets { get; private set; } = BuildDurationBuckets([]);

    /// <summary>Those started in the scope: a member's are the calls they started (<see cref="GroupCallRecord"/>).</summary>
    public int GroupCallsCount { get; private set; }

    /// <summary>Of the <see cref="TimedGroupCallsCount"/> calls alone.</summary>
    public long GroupCallsDurationSeconds { get; private set; }

    /// <summary>Group calls whose length the source keeps (a Messenger group call has none), not left open.</summary>
    public int TimedGroupCallsCount { get; private set; }

    /// <inheritdoc cref="GroupCallRecord.IsStillOpen"/>
    public int StillOpenGroupCallsCount { get; private set; }

    /// <inheritdoc cref="GroupCallRecord.IsLeftOpen"/>
    public int LeftOpenGroupCallsCount { get; private set; }

    public bool GroupCallDurationsUnknown => GroupCallsCount > 0 && TimedGroupCallsCount == 0;

    public double AverageGroupCallDurationSeconds { get; private set; }

    /// <summary>Months follow the clock, not the day boundary. Empty unless built with <c>byMonth</c>.</summary>
    public IReadOnlyList<MonthlyCallCount> MonthlyCalls { get; private set; } = [];

    /// <summary>One-to-one calls in message order; group calls are not among them.</summary>
    public IReadOnlyList<CallRecord> Calls { get; private set; } = [];

    /// <param name="groupCalls">The group calls the scope started, paired over the whole chat; without them, those the
    /// scope's own messages start.</param>
    public CallStatistics(MessagesCache cache, bool byMonth = false, IReadOnlyList<GroupCallRecord>? groupCalls = null)
    {
        CalculateOneToOneStats(cache.AllMessages, byMonth);
        CalculateGroupCallStats(groupCalls ?? GroupCallRecord.Of(cache.AllMessages.InSentOrder()));
    }

    private void CalculateOneToOneStats(IReadOnlyCollection<Message> messages, bool byMonth)
    {
        var callMessages = messages
            .Where(m => m.Call.Outcome is not null)
            .ToList();

        if (callMessages.IsEmpty())
            return;

        var calls = callMessages.Select(m => m.Call).ToList();

        Calls = [.. RecordsOf(callMessages)];

        AudioCallsCount = calls.Count(c => c.Type == CallType.AudioCall);
        VideoCallsCount = calls.Count(c => c.Type == CallType.VideoCall);
        TotalCallsCount = AudioCallsCount + VideoCallsCount;

        AudioCallsDurationSeconds = calls
            .Where(c => c.Type == CallType.AudioCall)
            .Sum(c => (long)c.TalkSeconds);

        VideoCallsDurationSeconds = calls
            .Where(c => c.Type == CallType.VideoCall)
            .Sum(c => (long)c.TalkSeconds);

        TotalDurationSeconds = AudioCallsDurationSeconds + VideoCallsDurationSeconds;

        CompletedCallsCount = calls.Count(c => c.Outcome == CallOutcome.Completed);
        MissedCallsCount = calls.Count(c => c.Outcome == CallOutcome.Missed);
        DeclinedCallsCount = calls.Count(c => c.Outcome == CallOutcome.Declined);
        MissedCallRate = (double)MissedCallsCount / TotalCallsCount;

        var timedCalls = calls.Where(c => c.Outcome == CallOutcome.Completed && c.TalkSeconds > 0).ToList();
        TimedCallsCount = timedCalls.Count;
        if (timedCalls.Count > 0)
        {
            AverageCallDurationSeconds = timedCalls.Average(c => c.TalkSeconds);
            LongestCallDurationSeconds = timedCalls.Max(c => c.TalkSeconds);
            ShortestCallDurationSeconds = timedCalls.Min(c => c.TalkSeconds);
            DurationBuckets = BuildDurationBuckets(timedCalls.Select(c => c.TalkSeconds));
        }

        if (byMonth)
            MonthlyCalls = BuildMonthlyCalls(callMessages);
    }

    private static IEnumerable<CallRecord> RecordsOf(IEnumerable<Message> callMessages)
    {
        foreach (var message in callMessages)
        {
            if (message.Call.Outcome is { } outcome)
                yield return new CallRecord(message.MessageId, message.Date, message.FromId, message.Call.Type, outcome, message.Call.TalkSeconds);
        }
    }

    private static IReadOnlyList<MonthlyCallCount> BuildMonthlyCalls(IEnumerable<Message> callMessages) =>
        callMessages
            .GroupBy(m => (m.Date.Year, m.Date.Month))
            .OrderBy(month => month.Key.Year).ThenBy(month => month.Key.Month)
            .Select(month => new MonthlyCallCount
            {
                Year = month.Key.Year,
                Month = month.Key.Month,
                CompletedAudioCount = month.Count(m => m.Call is { Outcome: CallOutcome.Completed, Type: CallType.AudioCall }),
                CompletedVideoCount = month.Count(m => m.Call is { Outcome: CallOutcome.Completed, Type: CallType.VideoCall }),
                MissedOrDeclinedCount = month.Count(m => m.Call.Outcome != CallOutcome.Completed),
            })
            .ToList();

    private static IReadOnlyList<MinuteBucket> BuildDurationBuckets(IEnumerable<int> durationsSeconds) =>
        MinuteHistogram.Count(durationsSeconds.Select(seconds => seconds / 60.0), StatisticsConstants.Calls.DurationBuckets);

    private void CalculateGroupCallStats(IReadOnlyList<GroupCallRecord> groupCalls)
    {
        if (groupCalls.IsEmpty())
            return;

        GroupCallsCount = groupCalls.Count;
        StillOpenGroupCallsCount = groupCalls.Count(call => call.IsStillOpen);
        LeftOpenGroupCallsCount = groupCalls.Count(call => call.IsLeftOpen);

        var timedSeconds = groupCalls.Where(call => call.IsTimed).Select(call => call.DurationSeconds ?? 0).ToList();
        TimedGroupCallsCount = timedSeconds.Count;
        GroupCallsDurationSeconds = timedSeconds.Sum(seconds => (long)seconds);
        if (timedSeconds.Count > 0)
            AverageGroupCallDurationSeconds = timedSeconds.Average();
    }
}
