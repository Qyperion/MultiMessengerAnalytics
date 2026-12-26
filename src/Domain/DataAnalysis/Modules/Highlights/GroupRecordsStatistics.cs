using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;

public sealed class GroupRecordsStatistics
{
    public FastestReplierRecord? FastestReplier { get; }

    public MostRepliedMessageRecord? MostRepliedToMessage { get; }

    public LongestThreadRecord? LongestThread { get; }

    public MostMentionedRecord? MostMentioned { get; }

    /// <summary>Most distinct speakers — turnout, not volume.</summary>
    public BiggestSessionRecord? BiggestSession { get; }

    public TimeOfDayRecord? EarlyBird { get; }

    public TimeOfDayRecord? NightOwl { get; }

    /// <param name="replies">Over the chronological messages.</param>
    internal GroupRecordsStatistics(
        ReplyGraph replies,
        IReadOnlyCollection<User> users,
        DialogSessionStatistics sessions,
        InteractionNetworkStatistics network,
        DayBoundary dayBoundary)
    {
        ArgumentNullException.ThrowIfNull(replies);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(network);

        var ordered = replies.Messages;
        if (ordered.IsEmpty())
            return;

        var nameById = ParticipantNames.ById(users);

        var participantIds = users.ToAttributableUserIdSet();
        FastestReplier = BuildFastestReplier(replies, participantIds, nameById);
        MostRepliedToMessage = BuildMostRepliedToMessage(replies, participantIds, nameById);
        LongestThread = BuildLongestThread(replies, nameById);
        MostMentioned = BuildMostMentioned(network, nameById);
        BiggestSession = BuildBiggestSession(sessions);
        (EarlyBird, NightOwl) = BuildTimeOfDayRecords(ordered, nameById, dayBoundary);
    }

    private static FastestReplierRecord? BuildFastestReplier(
        ReplyGraph replies, IReadOnlySet<string> participantIds, IReadOnlyDictionary<string, string> nameById)
    {
        // Going on from one's own message is no answer to anyone, however fast.
        return replies.Pairs
            .Where(pair => replies.TryGetRepliedMessage(replies.Messages[pair.ReplyIndex], participantIds, out _))
            .GroupBy(pair => replies.Messages[pair.ReplyIndex].FromId, pair => pair.ResponseTimeMinutes, StringComparer.Ordinal)
            .Where(latencies => latencies.Count() >= StatisticsConstants.GroupRecords.MinRepliesForRecord)
            .Select(latencies => new FastestReplierRecord
            {
                UserId = latencies.Key,
                Username = ParticipantNames.NameOrDash(nameById, latencies.Key),
                MedianResponseTimeMinutes = latencies.Median(minutes => minutes),
                ReplyCount = latencies.Count(),
            })
            .OrderBy(record => record.MedianResponseTimeMinutes)
            .ThenBy(record => record.UserId, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static MostRepliedMessageRecord? BuildMostRepliedToMessage(
        ReplyGraph replies, IReadOnlySet<string> participantIds, IReadOnlyDictionary<string, string> nameById)
    {
        var inboundReplies = new Dictionary<Message, int>(ReferenceEqualityComparer.Instance);
        foreach (var reply in replies.Messages)
        {
            if (replies.TryGetRepliedMessage(reply, participantIds, out var target))
                inboundReplies[target] = inboundReplies.GetValueOrDefault(target) + 1;
        }

        if (TopMessage.Of(inboundReplies.Select(inbound => (inbound.Key, inbound.Value))) is not (var top, var replyCount))
            return null;

        return new MostRepliedMessageRecord
        {
            MessageId = top.MessageId,
            UserId = top.FromId,
            Username = ParticipantNames.NameOrDash(nameById, top.FromId),
            ReplyCount = replyCount,
            Date = top.Date,
            TextPreview = TextPreview.Of(top.Text),
        };
    }

    private static LongestThreadRecord? BuildLongestThread(
        ReplyGraph replies, IReadOnlyDictionary<string, string> nameById)
    {
        LongestThreadRecord? best = null;

        foreach (var thread in replies.Threads)
        {
            var root = thread.Root;
            int distinctParticipants = thread.MessageIds
                .Select(id => replies.TryGetOriginal(id, out var threadMessage) && threadMessage.IsAuthored ? threadMessage.FromId : null)
                .OfType<string>()
                .Distinct(StringComparer.Ordinal)
                .Count();

            var candidate = new LongestThreadRecord
            {
                Length = thread.MessageIds.Count,
                DistinctParticipants = distinctParticipants,
                StarterMessageId = root.MessageId,
                StarterUserId = root.FromId,
                StarterUsername = ParticipantNames.NameOrDash(nameById, root.FromId),
                StarterPreview = TextPreview.Of(root.Text),
                StartDate = root.Date,
            };

            if (best is null
                || candidate.Length > best.Length
                || (candidate.Length == best.Length && candidate.StartDate < best.StartDate)
                || (candidate.Length == best.Length && candidate.StartDate == best.StartDate
                    && string.CompareOrdinal(candidate.StarterMessageId, best.StarterMessageId) < 0))
            {
                best = candidate;
            }
        }

        return best;
    }

    private static MostMentionedRecord? BuildMostMentioned(
        InteractionNetworkStatistics network, IReadOnlyDictionary<string, string> nameById)
    {
        if (network.TotalMentionInteractions == 0)
            return null;

        var top = network.MentionsReceivedByUserId
            .Where(entry => entry.Value > 0)
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key, StringComparer.Ordinal)
            .FirstOrDefault();

        if (top.Key is null)
            return null;

        return new MostMentionedRecord
        {
            UserId = top.Key,
            Username = ParticipantNames.NameOrDash(nameById, top.Key),
            MentionsReceived = top.Value,
        };
    }

    private static BiggestSessionRecord? BuildBiggestSession(DialogSessionStatistics sessions)
    {
        var top = sessions.Sessions
            .Select(session => (
                session.Start,
                Speakers: session.Messages.Select(message => message.FromId).Distinct(StringComparer.Ordinal).Count(),
                Messages: session.Messages.Count))
            .OrderByDescending(entry => entry.Speakers)
            .ThenByDescending(entry => entry.Messages)
            .ThenBy(entry => entry.Start)
            .FirstOrDefault();

        if (top.Speakers == 0)
            return null;

        return new BiggestSessionRecord
        {
            Start = top.Start,
            DistinctSpeakers = top.Speakers,
            MessagesCount = top.Messages,
        };
    }

    // Means and ranking from the day start, so 00:40 is late; a single qualifying member makes the pair meaningless.
    private static (TimeOfDayRecord? EarlyBird, TimeOfDayRecord? NightOwl) BuildTimeOfDayRecords(
        IReadOnlyList<Message> ordered, IReadOnlyDictionary<string, string> nameById, DayBoundary dayBoundary)
    {
        var eligible = ordered
            .Where(message => message.IsAuthored)
            .GroupBy(message => message.FromId, StringComparer.Ordinal)
            .Where(authored => authored.Count() >= StatisticsConstants.GroupRecords.MinMessagesForTimeRecord)
            .Select(authored => new TimeOfDayRecord
            {
                UserId = authored.Key,
                Username = ParticipantNames.NameOrDash(nameById, authored.Key),
                MeanTimeOfDay = dayBoundary.MeanTimeOfDay(authored.Select(message => message.Date)),
            })
            .OrderBy(record => dayBoundary.SinceStart(record.MeanTimeOfDay))
            .ThenBy(record => record.UserId, StringComparer.Ordinal)
            .ToList();

        var earlyBirdBefore = dayBoundary.SinceStart(StatisticsConstants.GroupRecords.EarlyBirdBefore);
        var nightOwlFrom = dayBoundary.SinceStart(StatisticsConstants.GroupRecords.NightOwlFrom);

        // With the day starting after the early bird's cut-off, the early window would wrap round into the night one.
        if (eligible.Count < 2 || earlyBirdBefore >= nightOwlFrom)
            return (null, null);

        var earliest = eligible[0];
        var latest = eligible[^1];
        return (
            dayBoundary.SinceStart(earliest.MeanTimeOfDay) < earlyBirdBefore ? earliest : null,
            dayBoundary.SinceStart(latest.MeanTimeOfDay) >= nightOwlFrom ? latest : null);
    }
}
