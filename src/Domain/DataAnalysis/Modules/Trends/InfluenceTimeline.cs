using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

public sealed class InfluenceTimeline
{
    /// <summary>Always carries all groupings (empty lists when there is no participant or no message).</summary>
    public IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<InfluenceTrendSeries>> PointsByGrouping { get; }

    /// <summary>Inside the pipeline the internal overload reuses the dialog's reply graph.</summary>
    public InfluenceTimeline(IReadOnlyCollection<Message> messages, IReadOnlyCollection<User> users)
        : this(new ReplyGraph(messages as IReadOnlyList<Message> ?? [.. messages]), users)
    {
    }

    internal InfluenceTimeline(ReplyGraph replies, IReadOnlyCollection<User> users)
    {
        ArgumentNullException.ThrowIfNull(replies);
        ArgumentNullException.ThrowIfNull(users);

        // Service lines may stand years off the history, which their dates would stretch.
        var authoredDates = replies.Messages.Where(message => message.IsAuthored).Select(message => message.Date).ToList();

        var participants = users
            .Where(user => !string.IsNullOrEmpty(user.Id))
            .DistinctBy(user => user.Id)
            .OrderBy(user => user.Id, StringComparer.Ordinal)
            .ToList();

        if (participants.Count == 0 || authoredDates.Count == 0)
        {
            PointsByGrouping = Enum.GetValues<TrendPeriodGrouping>()
                .ToDictionary(grouping => grouping, _ => (IReadOnlyList<InfluenceTrendSeries>)[]);
            return;
        }

        var participantIds = participants.ToAttributableUserIdSet();
        var eventsByUser = CollectEngagement(replies, participantIds);

        var first = authoredDates.Min();
        var last = authoredDates.Max();

        PointsByGrouping = Enum.GetValues<TrendPeriodGrouping>()
            .ToDictionary(grouping => grouping, grouping => BuildSeries(participants, eventsByUser, first, last, grouping));
    }

    private static Dictionary<string, List<EngagementEvent>> CollectEngagement(
        ReplyGraph replies, IReadOnlySet<string> participantIds)
    {
        var eventsByUser = new Dictionary<string, List<EngagementEvent>>(StringComparer.Ordinal);

        foreach (var message in replies.Messages)
        {
            if (message.IsAuthored && participantIds.Contains(message.FromId)
                && message.Reactions is { Count: > 0 })
            {
                Add(eventsByUser, message.FromId, new EngagementEvent(message.Date, RepliesReceived: 0, ReactionsReceived: message.ReactionsCount));
            }

            if (replies.TryGetRepliedParticipant(message, participantIds, out var repliedToId))
                Add(eventsByUser, repliedToId, new EngagementEvent(message.Date, RepliesReceived: 1, ReactionsReceived: 0));
        }

        return eventsByUser;
    }

    private static IReadOnlyList<InfluenceTrendSeries> BuildSeries(
        IReadOnlyList<User> participants,
        IReadOnlyDictionary<string, List<EngagementEvent>> eventsByUser,
        DateTime first, DateTime last, TrendPeriodGrouping grouping)
    {
        var period = TrendPeriods.ToPeriod(grouping);
        var starts = PeriodCalendar.EnumerateStarts(first, last, period);

        return participants
            .Select(user =>
            {
                var events = eventsByUser.GetValueOrDefault(user.Id) ?? [];
                var points = PeriodBucketer.Aggregate(
                    starts, period, events,
                    engagement => engagement.Date,
                    () => new EngagementAccumulator(),
                    (accumulator, engagement) => accumulator.Add(engagement),
                    (accumulator, start) => accumulator.ToPoint(start));
                return new InfluenceTrendSeries(user.Id, user.FullName, points);
            })
            .ToList();
    }

    private static void Add(Dictionary<string, List<EngagementEvent>> eventsByUser, string userId, EngagementEvent engagement)
    {
        if (!eventsByUser.TryGetValue(userId, out var list))
        {
            list = [];
            eventsByUser[userId] = list;
        }
        list.Add(engagement);
    }

    private readonly record struct EngagementEvent(DateTime Date, int RepliesReceived, int ReactionsReceived);

    private sealed class EngagementAccumulator
    {
        private int _replies;
        private int _reactions;

        public void Add(EngagementEvent engagement)
        {
            _replies += engagement.RepliesReceived;
            _reactions += engagement.ReactionsReceived;
        }

        public InfluenceTrendPoint ToPoint(DateTime periodStart) => new()
        {
            PeriodStart = periodStart,
            RepliesReceived = _replies,
            ReactionsReceived = _reactions,
        };
    }
}
