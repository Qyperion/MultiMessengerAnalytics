using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed class DialogSessionStatistics
{
    public TimeSpan PauseThreshold { get; }
    public IReadOnlyList<DialogSession> Sessions { get; }
    public int SessionsCount => Sessions.Count;
    public double AverageMessagesPerSession { get; }
    public double MedianMessagesPerSession { get; }
    public TimeSpan AverageSessionDuration { get; }
    public TimeSpan MedianSessionDuration { get; }
    public IReadOnlyDictionary<string, int> SessionLengthDistribution { get; }
    public IReadOnlyList<MinuteBucket> SessionDurationDistribution { get; }

    public DialogSessionStatistics(IReadOnlyList<Message> orderedMessages, StatisticsConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(orderedMessages);

        var pauseThreshold = configuration.SessionPauseThreshold;
        if (pauseThreshold <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(configuration), "Pause threshold must be positive.");

        PauseThreshold = pauseThreshold;
        Sessions = BuildSessions(orderedMessages, pauseThreshold);
        SessionLengthDistribution = BuildLengthDistribution(Sessions);
        SessionDurationDistribution = MinuteHistogram.Count(
            Sessions.Select(s => s.Duration.TotalMinutes), StatisticsConstants.Sessions.DurationBuckets);

        if (Sessions.IsEmpty())
            return;

        AverageMessagesPerSession = Sessions.Average(s => s.Messages.Count);
        AverageSessionDuration = TimeSpan.FromTicks((long)Sessions.Average(s => s.Duration.Ticks));

        MedianMessagesPerSession = Sessions.Median(s => s.Messages.Count);
        MedianSessionDuration = Sessions.Median(s => s.Duration);
    }

    // Only messages with an author: a line with none neither breaks a pause nor opens, extends or makes up a session.
    private static List<DialogSession> BuildSessions(IReadOnlyList<Message> orderedMessages, TimeSpan pauseThreshold)
    {
        var sessions = new List<DialogSession>();
        List<Message> currentMessages = [];
        TimeSpan? currentGapBefore = null;

        foreach (var message in orderedMessages)
        {
            if (!message.IsAuthored)
                continue;

            var gap = currentMessages.Count > 0 ? message.Date - currentMessages[^1].Date : TimeSpan.Zero;
            if (gap >= pauseThreshold)
            {
                sessions.Add(CreateSession(sessions.Count, currentMessages, currentGapBefore));
                currentGapBefore = gap;
                currentMessages = [];
            }

            currentMessages.Add(message);
        }

        if (currentMessages.Count > 0)
            sessions.Add(CreateSession(sessions.Count, currentMessages, currentGapBefore));
        return sessions;
    }

    private static DialogSession CreateSession(int index, IReadOnlyList<Message> messages, TimeSpan? gapBefore)
    {
        return new DialogSession
        {
            Index = index,
            Start = messages[0].Date,
            End = messages[^1].Date,
            Messages = messages,
            GapBefore = gapBefore
        };
    }

    private static IReadOnlyDictionary<string, int> BuildLengthDistribution(IReadOnlyList<DialogSession> sessions)
    {
        var lengthBuckets = StatisticsConstants.Sessions.LengthBuckets;
        var buckets = lengthBuckets.ToDictionary(bucket => bucket.Label, _ => 0);

        foreach (var session in sessions)
        {
            if (BucketIndex.OfSessionLength(session.Messages.Count) is { } index)
                buckets[lengthBuckets[index].Label]++;
        }

        return buckets;
    }
}
